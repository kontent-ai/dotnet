using System.IO.Pipelines;
using System.Net;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Generated;
using Kontent.Ai.Delivery.Caching;
using Kontent.Ai.Delivery.Tests.Models.ContentTypes;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.Caching;

/// <summary>
/// Integration tests for end-to-end caching scenarios with DeliveryClient.
/// Tests the complete flow: API call → caching → cache hit → invalidation.
/// </summary>
public partial class CachingIntegrationTests
{
    private const string ItemCodename = "coffee_beverages_explained";
    private const string ClientName = "test";

    // The entries that expire in these tests live for one millisecond, so this is a wide margin rather than a race.
    private static readonly TimeSpan ExpiryWait = TimeSpan.FromMilliseconds(30);

    private readonly Guid _guid = Guid.NewGuid();
    private string BaseUrl => $"https://deliver.kontent.ai/{_guid}";
    private string PreviewBaseUrl => $"https://preview-deliver.kontent.ai/{_guid}";

    [Theory]
    [InlineData("item", "items/coffee_beverages_explained", "coffee_beverages_explained.json")]
    [InlineData("items", "items", "articles.json")]
    [InlineData("type", "types/article", null)]
    [InlineData("types", "types", "types_accessory.json")]
    [InlineData("taxonomies", "taxonomies", "taxonomies_multiple.json")]
    public async Task CacheFill_BuilderChangedAfterTheLookup_StoresTheQueryThatProducedTheKey(string kind, string path, string? fixture)
    {
        var body = fixture is null
            ? """{"system":{"id":"b2c14f2c-6467-460b-a70b-bca17972a33a","name":"Article","codename":"article","last_modified":"2024-01-01T00:00:00Z"},"elements":{}}"""
            : await ReadFixtureAsync($"DeliveryClient/{fixture}");
        var mock = new MockHttpMessageHandler();
        var requests = new List<string>();
        mock.When($"{BaseUrl}/{path}").Respond(request =>
        {
            requests.Add(request.RequestUri!.Query);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };
        });
        var cache = new TestCacheManager();
        var services = new ServiceCollection();
        AddClient(services, ClientName, new DeliveryOptions { EnvironmentId = _guid.ToString() }, mock, d => d.UseCacheManager(_ => cache));
        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredKeyedService<IDeliveryClient>(ClientName);

        var (execute, change) = CreateQuery();
        cache.BeforeFill = change;
        var filled = await execute();
        var (executeAgain, _) = CreateQuery();
        var served = await executeAgain();

        Assert.False(filled);
        Assert.True(served);
        Assert.DoesNotContain("late", Assert.Single(requests));

        // Each query reports whether it was a cache hit, so the result types need no common shape.
        (Func<Task<bool>> Execute, Action Change) CreateQuery()
        {
            switch (kind)
            {
                case "item":
                    var item = client.GetItem<Article>("coffee_beverages_explained").WithElements("title");
                    return (async () => (await item.ExecuteAsync()).IsCacheHit, () => item.WithElements("late"));
                case "items":
                    var items = client.GetItems<Article>().Limit(1);
                    return (async () => (await items.ExecuteAsync()).IsCacheHit, () => items.Where(f => f.System("codename").IsEqualTo("late")));
                case "type":
                    var type = client.GetType("article").WithElements("title");
                    return (async () => (await type.ExecuteAsync()).IsCacheHit, () => type.WithElements("late"));
                case "types":
                    var types = client.GetTypes().Limit(1);
                    return (async () => (await types.ExecuteAsync()).IsCacheHit, () => types.WithElements("late"));
                default:
                    var taxonomies = client.GetTaxonomies().Limit(1);
                    return (async () => (await taxonomies.ExecuteAsync()).IsCacheHit, () => taxonomies.Where(f => f.System("codename").IsEqualTo("late")));
            }
        }
    }

    public static TheoryData<bool, string, string> QueriesWithDependencies => ForBothCaches(
        ("item", "item_americano item_coffee_beverages_explained item_how_to_make_a_cappuccino taxonomy_personas type_article type_hosted_video type_tweet"),
        ("items", "item_about_us item_aeropress item_how_we_roast_our_coffees item_how_we_source_our_coffees item_on_roasts item_our_philosophy scope_items_list taxonomy_manufacturer taxonomy_product_status type_about_us type_brewer type_fact_about_us"),
        ("type", "type_article"),
        ("types", "scope_types_list type_accessory type_article type_brewer type_cafe type_coffee type_fact_about_us type_grinder type_hero_unit type_home type_hosted_video type_office type_tweet"),
        ("taxonomy", "taxonomy_personas"),
        ("taxonomies", "scope_taxonomies_list taxonomy_personas taxonomy_processing taxonomy_product_status"));

    [Theory]
    [MemberData(nameof(QueriesWithDependencies))]
    public async Task SecondRead_IsServedFromCache_WithTheDependencyKeysOfTheFill(bool hybrid, string query, string dependencies)
    {
        var origin = new FixtureOrigin();
        using var provider = BuildProvider(origin, hybrid);
        var client = GetClient(provider);

        var filled = await ReadAsync(client, query);
        var served = await ReadAsync(client, query);

        Assert.Equal(ResponseSource.Origin, filled.Source);
        Assert.False(filled.IsCacheHit);
        Assert.True(filled.HasHeaders);
        Assert.Equal(dependencies, filled.Dependencies);

        Assert.Equal(ResponseSource.Cache, served.Source);
        Assert.True(served.IsCacheHit);
        Assert.False(served.HasHeaders);
        Assert.Equal(dependencies, served.Dependencies);

        Assert.NotEmpty(served.Content);
        Assert.Equal(filled.Content, served.Content);
        Assert.Equal(1, origin.RequestCount);
    }

    public static TheoryData<bool, string, string> InvalidatedQueries => ForBothCaches(
        ($"item_{ItemCodename}", "item"),
        ("type_article", "item, type, types, types projected"),
        ("type_tweet", "item, types, types projected"),
        ("type_brewer", "items, items projected, types, types projected"),
        ("type_unrelated", ""),
        ("item_americano", "item"),
        ("taxonomy_personas", "item, taxonomy, taxonomies, taxonomies limited"),
        (DeliveryCacheDependencies.ItemsListScope, "items, items projected"),
        (DeliveryCacheDependencies.TypesListScope, "types, types projected"),
        (DeliveryCacheDependencies.TaxonomiesListScope, "taxonomies, taxonomies limited"));

    [Theory]
    [MemberData(nameof(InvalidatedQueries))]
    public async Task Invalidation_RefreshesExactlyTheDependentQueries(bool hybrid, string dependency, string refreshed)
    {
        string[] queries =
        [
            "item", "items", "items projected", "type", "types", "types projected", "taxonomy", "taxonomies", "taxonomies limited",
        ];
        using var provider = BuildProvider(new FixtureOrigin(), hybrid);
        var client = GetClient(provider);
        foreach (var query in queries)
        {
            Assert.False((await ReadAsync(client, query)).IsCacheHit, query);
            Assert.True((await ReadAsync(client, query)).IsCacheHit, query);
        }

        await GetCacheManager(provider).InvalidateAsync([dependency]);

        List<string> missed = [];
        foreach (var query in queries)
        {
            if (!(await ReadAsync(client, query)).IsCacheHit)
                missed.Add(query);
        }

        Assert.Equal(refreshed, string.Join(", ", missed));
    }

    [Fact]
    public async Task FiltersInAnotherOrder_HitTheSameEntry()
    {
        var origin = new FixtureOrigin();
        using var provider = BuildProvider(origin);
        var client = GetClient(provider);

        var filled = await client.GetItems<Article>()
            .Where(f => f.System("collection").IsEqualTo("default"))
            .Where(f => f.Element("title").IsNotEqualTo("Draft"))
            .ExecuteAsync();
        var reordered = await client.GetItems<Article>()
            .Where(f => f.Element("title").IsNotEqualTo("Draft"))
            .Where(f => f.System("collection").IsEqualTo("default"))
            .ExecuteAsync();
        var otherValue = await client.GetItems<Article>()
            .Where(f => f.Element("title").IsNotEqualTo("Archived"))
            .Where(f => f.System("collection").IsEqualTo("default"))
            .ExecuteAsync();

        Assert.False(filled.IsCacheHit);
        Assert.True(reordered.IsCacheHit);
        Assert.False(otherValue.IsCacheHit);
        Assert.Equal(2, origin.RequestCount);
    }

    [Fact]
    public async Task DifferentModelsOfOneItem_DoNotEvictEachOther()
    {
        using var provider = BuildProvider(new FixtureOrigin());
        var client = GetClient(provider);

        Assert.False((await client.GetItem<Article>(ItemCodename).ExecuteAsync()).IsCacheHit);
        Assert.False((await client.GetItem<Accessory>(ItemCodename).ExecuteAsync()).IsCacheHit);
        Assert.True((await client.GetItem<Article>(ItemCodename).ExecuteAsync()).IsCacheHit);
    }

    [Theory]
    [InlineData("item")]
    [InlineData("items")]
    [InlineData("type")]
    [InlineData("types")]
    [InlineData("taxonomy")]
    [InlineData("taxonomies")]
    public async Task ExpirationOfTheQuery_WinsOverTheDefault(string query)
    {
        using var provider = BuildProvider(new FixtureOrigin(), cache: options => options.DefaultExpiration = TimeSpan.FromMilliseconds(1));
        var client = GetClient(provider);

        Assert.False((await ReadAsync(client, query, expiration: TimeSpan.FromMinutes(10))).IsCacheHit);
        await Task.Delay(ExpiryWait);

        Assert.True((await ReadAsync(client, query)).IsCacheHit);
    }

    [Theory]
    [InlineData("item")]
    [InlineData("items")]
    [InlineData("type")]
    [InlineData("types")]
    [InlineData("taxonomy")]
    [InlineData("taxonomies")]
    public async Task WaitForLoadingNewContent_BypassesAFilledCache(string query)
    {
        var origin = new FixtureOrigin();
        using var provider = BuildProvider(origin);
        var client = GetClient(provider);

        Assert.False((await ReadAsync(client, query)).IsCacheHit);
        Assert.False(origin.WaitRequested);

        Assert.False((await ReadAsync(client, query, wait: true)).IsCacheHit);
        Assert.True(origin.WaitRequested);

        Assert.True((await ReadAsync(client, query)).IsCacheHit);
    }

    [Fact]
    public async Task ProductionAndPreviewClients_OnlyProductionCaches()
    {
        var origin = new FixtureOrigin();
        var services = new ServiceCollection();
        AddClient(services, "production", new DeliveryOptions { EnvironmentId = _guid.ToString() }, origin, d => d.UseMemoryCache());
        AddClient(
            services,
            "preview",
            new DeliveryOptions { EnvironmentId = _guid.ToString(), UsePreviewApi = true, PreviewApiKey = "preview.api.key" },
            origin,
            d => d.UseMemoryCache());
        using var provider = services.BuildServiceProvider();
        var production = provider.GetRequiredKeyedService<IDeliveryClient>("production");
        var preview = provider.GetRequiredKeyedService<IDeliveryClient>("preview");

        Assert.False(await IsHitAsync(production, ItemCodename));
        Assert.True(await IsHitAsync(production, ItemCodename));
        Assert.False(await IsHitAsync(preview, ItemCodename));
        Assert.False(await IsHitAsync(preview, ItemCodename));
        Assert.Equal(3, origin.RequestCount);
    }

    [Fact]
    public async Task MemoryCache_RuntimeDefaultRenditionPresetChange_UsesExistingCacheUntilPurged()
    {
        var options = new DeliveryOptions { EnvironmentId = _guid.ToString(), DefaultRenditionPreset = "default" };
        using var provider = BuildProvider(new FixtureOrigin(), options: options);
        var client = GetClient(provider);

        var filled = await client.GetItem<Article>(ItemCodename).ExecuteAsync();

        options.DefaultRenditionPreset = null;
        provider.GetRequiredService<IOptionsMonitorCache<DeliveryOptions>>().TryRemove(ClientName);
        var served = await client.GetItem<Article>(ItemCodename).ExecuteAsync();

        Assert.True(await Assert.IsAssignableFrom<IDeliveryCachePurger>(GetCacheManager(provider)).PurgeAsync());
        var refilled = await client.GetItem<Article>(ItemCodename).ExecuteAsync();

        Assert.True(served.IsCacheHit);
        Assert.False(refilled.IsCacheHit);
        Assert.EndsWith("?w=200&h=150&fit=clip&rect=7,23,300,200", TeaserUrl(filled), StringComparison.Ordinal);
        Assert.Equal(TeaserUrl(filled), TeaserUrl(served));
        Assert.DoesNotContain("?", TeaserUrl(refilled), StringComparison.Ordinal);

        static string TeaserUrl(IDeliveryResult<IContentItem<Article>> result) => Assert.Single(result.Value.Elements.TeaserImage!).Url;
    }

    [Fact]
    public async Task DynamicQueries_AreNotCached()
    {
        var origin = new FixtureOrigin();
        using var provider = BuildProvider(origin);
        var client = GetClient(provider);

        for (var read = 0; read < 2; read++)
        {
            var item = await client.GetItem(ItemCodename).ExecuteAsync();
            var items = await client.GetItems().ExecuteAsync();
            Assert.True(item.IsSuccess);
            Assert.True(items.IsSuccess);
            Assert.False(item.IsCacheHit);
            Assert.False(items.IsCacheHit);
        }

        Assert.Equal(4, origin.RequestCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClientWithoutItsOwnCacheManager_AlwaysHitsTheApi(bool unkeyedManagerRegistered)
    {
        var origin = new FixtureOrigin();
        var services = new ServiceCollection();
        services.AddSingleton<ITypeProvider, GeneratedTypeProvider>();
        if (unkeyedManagerRegistered)
        {
            services.AddMemoryCache();
            services.AddSingleton<IDeliveryCacheManager>(sp =>
                FusionCacheManager.CreateMemory(sp.GetRequiredService<IMemoryCache>(), new DeliveryCacheOptions()));
        }

        services.AddDeliveryClient(
            new DeliveryOptions { EnvironmentId = _guid.ToString() },
            d => d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => origin));
        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IDeliveryClient>();

        for (var read = 0; read < 2; read++)
        {
            var item = await ReadAsync(client, "item");
            var items = await ReadAsync(client, "items");
            Assert.False(item.IsCacheHit);
            Assert.False(items.IsCacheHit);
            Assert.True(item.HasHeaders);
        }

        Assert.Equal(4, origin.RequestCount);
    }

    [Fact]
    public async Task MemoryCache_SizeLimit_StillStoresAndServesAfterManyDependencyKeys()
    {
        using var provider = await BuildSizeLimitedServiceProviderAsync(sizeLimit: 100, compactionPercentage: 0.25);
        var client = provider.GetRequiredKeyedService<IDeliveryClient>(ClientName);

        // The second read of an item is the one that looks its dependency keys up.
        for (var i = 0; i < 200; i++)
        {
            await IsHitAsync(client, $"further_{i}");
            await IsHitAsync(client, $"further_{i}");
        }

        // The cache compacts itself on a pool thread when a write does not fit; done here so the test need not wait for it.
        ((MemoryCache)provider.GetRequiredService<IMemoryCache>()).Compact(0.25);

        string[] hot = ["hot_1", "hot_2", "hot_3"];
        foreach (var codename in hot)
        {
            Assert.False(await IsHitAsync(client, codename));
        }

        foreach (var codename in hot)
        {
            Assert.True(await IsHitAsync(client, codename));
        }
    }

    [Fact]
    public async Task MemoryCache_SizeLimit_InvalidationAtCapacityTakesEffect()
    {
        // No compaction: it could evict the invalidated entry and hide an invalidation that was not stored.
        const int limit = 10;
        using var provider = await BuildSizeLimitedServiceProviderAsync(limit, compactionPercentage: 0);
        var client = provider.GetRequiredKeyedService<IDeliveryClient>(ClientName);
        var cacheManager = provider.GetRequiredKeyedService<IDeliveryCacheManager>(ClientName);
        for (var i = 0; i < limit; i++)
        {
            Assert.False(await IsHitAsync(client, $"article_{i}"));
        }

        Assert.True(await cacheManager.InvalidateAsync(["item_article_0"]));

        Assert.False(await IsHitAsync(client, "article_0"));
        Assert.True(await IsHitAsync(client, "article_1"));
    }

    [Theory]
    [InlineData("item", false)]
    [InlineData("item", true)]
    [InlineData("items", false)]
    [InlineData("items", true)]
    [InlineData("types", false)]
    [InlineData("taxonomies", false)]
    public async Task ConcurrentMisses_AreCoalescedToOneRequest(string query, bool hybrid)
    {
        var answer = new TaskCompletionSource();
        var origin = new FixtureOrigin { Answer = answer.Task };
        using var provider = BuildProvider(origin, hybrid);
        var client = GetClient(provider);

        var pending = Enumerable.Range(0, 12).Select(_ => ReadAsync(client, query)).ToArray();
        await origin.FirstRequest.WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Delay(30); // Time for a miss that was not coalesced to send its own request.
        answer.SetResult();
        var reads = await Task.WhenAll(pending);

        Assert.Equal(1, origin.RequestCount);
        Assert.Single(reads, read => !read.IsCacheHit);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvalidationDuringAFill_LeavesNoHitForTheNextRead(bool hybrid)
    {
        var answer = new TaskCompletionSource();
        var origin = new FixtureOrigin { Answer = answer.Task };
        using var provider = BuildProvider(origin, hybrid);
        var client = GetClient(provider);

        var fill = ReadAsync(client, "items");
        await origin.FirstRequest.WaitAsync(TimeSpan.FromSeconds(5));
        await GetCacheManager(provider).InvalidateAsync([DeliveryCacheDependencies.ItemsListScope]);
        answer.SetResult();
        await fill;

        Assert.False((await ReadAsync(client, "items")).IsCacheHit);
        Assert.Equal(2, origin.RequestCount);
    }

    [Fact]
    public async Task HybridCache_DistributedCacheOutage_IsLoggedAndQueriesStillSucceed()
    {
        // The origin answers the first query and the memory tier the second. Working the outage around is only
        // acceptable if it is visible: FusionCache logs it under its own category.
        var origin = new FixtureOrigin();
        var logs = new CategoryCollectingLoggerProvider();
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(logs));
        services.AddSingleton<IDistributedCache>(new ThrowingDistributedCache());
        AddClient(services, ClientName, new DeliveryOptions { EnvironmentId = _guid.ToString() }, origin, d => d.UseHybridCache());
        using var provider = services.BuildServiceProvider();
        var client = GetClient(provider);

        Assert.Equal(ResponseSource.Origin, (await ReadAsync(client, "types")).Source);
        Assert.Equal(ResponseSource.Cache, (await ReadAsync(client, "types")).Source);

        Assert.Equal(1, origin.RequestCount);
        Assert.Contains(logs.Entries, e => e.Category == "ZiggyCreatures.Caching.Fusion.FusionCache" && e.Level >= LogLevel.Warning);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task FailSafe_AnOutageAfterExpiry_IsServedStaleThroughTheThrottleWindow(bool hybrid, bool callbackTurnsOffSyncEventHandlers)
    {
        var origin = new FixtureOrigin();
        using var provider = BuildFailSafeProvider(origin, hybrid, cache =>
        {
            cache.DefaultExpiration = TimeSpan.FromMilliseconds(1);
            cache.FailSafeThrottleDuration = TimeSpan.FromMinutes(1);
            if (callbackTurnsOffSyncEventHandlers)
            {
                cache.ConfigureFusionCache(fusion => fusion.EnableSyncEventHandlersExecution = false);
            }
        });
        var client = GetClient(provider);
        var filled = await ReadAsync(client, "item");
        await Task.Delay(ExpiryWait);

        origin.Failure = HttpStatusCode.InternalServerError;
        var stale = await ReadAsync(client, "item");
        var throttled = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => ReadAsync(client, "item")));

        Assert.Equal(ResponseSource.Origin, filled.Source);
        Assert.All([stale, .. throttled], read =>
            Assert.Equal(filled with { Source = ResponseSource.FailSafe, IsCacheHit = true, HasHeaders = false }, read));
        Assert.Equal(2, origin.RequestCount);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task FailSafe_AnAnswerAfterInvalidation_IsNotServedStale(bool hybrid, bool bodyInterrupted)
    {
        // A webhook evicts the item and the API then says it is gone. Fail-safe is for an origin that
        // cannot be reached; an answer, however unwelcome, is not an outage, so the stale copy is dropped
        // rather than served - otherwise unpublishing would not take effect until FailSafeMaxDuration ran out.
        var mock = new MockHttpMessageHandler();
        using var provider = BuildFailSafeProvider(mock, hybrid);
        var client = GetClient(provider);
        await FillAndInvalidateItemAsync(mock, provider);

        // The status is the answer, whether or not the body that explains it arrives.
        var body = new Pipe();
        await body.Writer.WriteAsync("""{"message":"The requested content item was not found.","error_code":100}"""u8.ToArray());
        await body.Writer.CompleteAsync(bodyInterrupted ? new IOException("The connection was closed.") : null);
        mock.Expect($"{BaseUrl}/items/{ItemCodename}")
            .Respond(_ => new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StreamContent(body.Reader.AsStream()) });
        var gone = await client.GetItem<Article>(ItemCodename).ExecuteAsync();

        Assert.False(gone.IsSuccess);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        Assert.Equal(ResponseSource.Origin, gone.ResponseSource);

        // The stale copy went with the answer: an outage now has nothing to fall back on.
        mock.Expect($"{BaseUrl}/items/{ItemCodename}")
            .Respond(HttpStatusCode.ServiceUnavailable, "application/json", """{"message":"Service unavailable","error_code":503}""");
        var outage = await client.GetItem<Article>(ItemCodename).ExecuteAsync();

        Assert.False(outage.IsSuccess);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, outage.StatusCode);
        mock.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task FailSafe_AnOutageAfterInvalidation_IsServedStale(bool hybrid, bool connectionRefused)
    {
        var mock = new MockHttpMessageHandler();
        using var provider = BuildFailSafeProvider(mock, hybrid);
        await FillAndInvalidateItemAsync(mock, provider);

        var outage = mock.Expect($"{BaseUrl}/items/{ItemCodename}");
        if (connectionRefused)
            outage.Throw(new HttpRequestException("Connection refused"));
        else
            outage.Respond(HttpStatusCode.ServiceUnavailable, "application/json", """{"message":"Service unavailable","error_code":503}""");
        var served = await GetClient(provider).GetItem<Article>(ItemCodename).ExecuteAsync();

        Assert.True(served.IsSuccess);
        Assert.Equal(ResponseSource.FailSafe, served.ResponseSource);
        Assert.Contains($"item_{ItemCodename}", served.DependencyKeys!);
        mock.VerifyNoOutstandingExpectation();
    }

    private static Task<string> ReadFixtureAsync(string fixtureRelativePath) =>
        File.ReadAllTextAsync(Path.Combine(Environment.CurrentDirectory, "Fixtures", fixtureRelativePath));

    private static TheoryData<bool, string, string> ForBothCaches(params (string Subject, string Expected)[] rows)
    {
        var data = new TheoryData<bool, string, string>();
        foreach (var (subject, expected) in rows)
        {
            data.Add(false, subject, expected);
            data.Add(true, subject, expected);
        }

        return data;
    }

    private static async Task<Read> ReadAsync(IDeliveryClient client, string query, TimeSpan? expiration = null, bool wait = false)
    {
        return query switch
        {
            "item" => Describe(
                await client.GetItem<Article>(ItemCodename).WithCacheExpiration(expiration).WaitForLoadingNewContent(wait).ExecuteAsync(),
                item => [item.Elements.Title]),
            "items" => Describe(await Items().ExecuteAsync(), Codenames),
            "items projected" => Describe(await Items().WithElements("title").ExecuteAsync(), Codenames),
            "type" => Describe(
                await client.GetType("article").WithCacheExpiration(expiration).WaitForLoadingNewContent(wait).ExecuteAsync(),
                type => [type.System.Name]),
            "types" => Describe(await Types().ExecuteAsync(), TypeCodenames),
            "types projected" => Describe(await Types().WithElements("title").ExecuteAsync(), TypeCodenames),
            "taxonomy" => Describe(
                await client.GetTaxonomy("personas").WithCacheExpiration(expiration).WaitForLoadingNewContent(wait).ExecuteAsync(),
                taxonomy => [taxonomy.System.Codename]),
            "taxonomies" => Describe(await Taxonomies().ExecuteAsync(), TaxonomyCodenames),
            "taxonomies limited" => Describe(await Taxonomies().Limit(2).ExecuteAsync(), TaxonomyCodenames),
            _ => throw new ArgumentOutOfRangeException(nameof(query), query, null),
        };

        IItemsQuery<Article> Items() => client.GetItems<Article>().WithCacheExpiration(expiration).WaitForLoadingNewContent(wait);
        ITypesQuery Types() => client.GetTypes().WithCacheExpiration(expiration).WaitForLoadingNewContent(wait);
        ITaxonomiesQuery Taxonomies() => client.GetTaxonomies().WithCacheExpiration(expiration).WaitForLoadingNewContent(wait);

        static IEnumerable<string?> TypeCodenames(IDeliveryTypeListingResponse list) => list.Types.Select(type => type.System.Codename);
        static IEnumerable<string?> TaxonomyCodenames(IDeliveryTaxonomyListingResponse list) => list.Taxonomies.Select(taxonomy => taxonomy.System.Codename);
        static IEnumerable<string?> Codenames(IDeliveryItemListingResponse<Article> list) => list.Items.Select(item => item.System.Codename);

        static Read Describe<T>(IDeliveryResult<T> result, Func<T, IEnumerable<string?>> content)
        {
            Assert.True(result.IsSuccess, result.Error?.Message);
            return new Read(
                result.IsCacheHit,
                result.ResponseSource,
                result.ResponseHeaders is not null,
                string.Join(" ", content(result.Value)),
                string.Join(" ", (result.DependencyKeys ?? []).Order(StringComparer.Ordinal)));
        }
    }

    private static IDeliveryClient GetClient(IServiceProvider provider) => provider.GetRequiredKeyedService<IDeliveryClient>(ClientName);

    private static IDeliveryCacheManager GetCacheManager(IServiceProvider provider) => provider.GetRequiredKeyedService<IDeliveryCacheManager>(ClientName);

    private ServiceProvider BuildProvider(
        HttpMessageHandler httpHandler,
        bool hybrid = false,
        DeliveryOptions? options = null,
        Action<DeliveryCacheOptions>? cache = null)
    {
        var services = new ServiceCollection();
        AddClient(services, ClientName, options ?? new DeliveryOptions { EnvironmentId = _guid.ToString() }, httpHandler, d =>
        {
            if (hybrid)
            {
                d.Services.AddDistributedMemoryCache();
                d.UseHybridCache(cache);
            }
            else
            {
                d.UseMemoryCache(cache);
            }
        });
        return services.BuildServiceProvider();
    }

    // Resilience off so a failing origin answers once rather than after the pipeline's retries, and
    // no throttle so every call reaches the origin.
    private ServiceProvider BuildFailSafeProvider(HttpMessageHandler httpHandler, bool hybrid, Action<DeliveryCacheOptions>? cache = null)
        => BuildProvider(httpHandler, hybrid, new DeliveryOptions { EnvironmentId = _guid.ToString(), EnableResilience = false }, options =>
        {
            options.IsFailSafeEnabled = true;
            options.FailSafeMaxDuration = TimeSpan.FromMinutes(5);
            options.FailSafeThrottleDuration = TimeSpan.Zero;
            cache?.Invoke(options);
        });

    private static void AddClient(
        IServiceCollection services,
        string clientName,
        DeliveryOptions options,
        HttpMessageHandler httpHandler,
        Action<IDeliveryClientBuilder> configure)
    {
        services.AddSingleton<ITypeProvider, GeneratedTypeProvider>();
        services.AddDeliveryClient(clientName, d =>
        {
            d.Options.Configure(options.CopyTo);
            d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => httpHandler);
            d.TuneRetry(retry => retry.Delay = TimeSpan.FromMilliseconds(1));
            configure(d);
        });
    }

    private async Task FillAndInvalidateItemAsync(MockHttpMessageHandler mock, IServiceProvider provider)
    {
        mock.Expect($"{BaseUrl}/items/{ItemCodename}")
            .Respond("application/json", await ReadFixtureAsync($"DeliveryClient/{ItemCodename}.json"));
        Assert.True((await GetClient(provider).GetItem<Article>(ItemCodename).ExecuteAsync()).IsSuccess);
        await GetCacheManager(provider).InvalidateAsync([$"item_{ItemCodename}"]);
    }

    // Answers any item codename, so a test can fill the cache with as many distinct items as it needs.
    private async Task<ServiceProvider> BuildSizeLimitedServiceProviderAsync(long sizeLimit, double compactionPercentage)
    {
        var fixture = await ReadFixtureAsync("DeliveryClient/coffee_beverages_explained.json");
        var mock = new MockHttpMessageHandler();
        mock.When($"{BaseUrl}/items/*").Respond(request => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                fixture.Replace("coffee_beverages_explained", request.RequestUri!.Segments[^1], StringComparison.Ordinal),
                System.Text.Encoding.UTF8,
                "application/json")
        });

        var services = new ServiceCollection();
        services.AddMemoryCache(options =>
        {
            options.SizeLimit = sizeLimit;
            options.CompactionPercentage = compactionPercentage;
        });
        AddClient(services, ClientName, new DeliveryOptions { EnvironmentId = _guid.ToString() }, mock, d => d.UseMemoryCache());
        return services.BuildServiceProvider();
    }

    private static async Task<bool> IsHitAsync(IDeliveryClient client, string codename)
    {
        var result = await client.GetItem<Article>(codename).ExecuteAsync();
        Assert.True(result.IsSuccess);
        return result.IsCacheHit;
    }
}
