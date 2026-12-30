using System.Net;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.Json.Nodes;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Caching;
using Kontent.Ai.Delivery.Generated;
using Kontent.Ai.Delivery.Tests.Models.ContentTypes;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Kontent.Ai.Delivery.Tests.Caching;

/// <summary>
/// A hybrid entry stores raw JSON and keeps the value its first hit restored. These tests pin who may share that
/// value, and that it lives no longer than the entry.
/// </summary>
public class HybridHitTests
{
    private const string Codename = "coffee_beverages_explained";
    private const string LinkingCodename = "on_roasts";
    private const string TitleV1 = "Coffee Beverages Explained";
    private const string TitleV2 = "Coffee Beverages Revisited";
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

    private readonly string _environmentId = Guid.NewGuid().ToString();

    [Fact]
    public async Task ItemHits_ShareOneInstance_AndHydrateOnce()
    {
        using var manager = NewManager();
        using var client = CreateClient(manager, new Origin(await ReadFixtureAsync("coffee_beverages_explained.json")));

        await client.GetItem<CountedArticle>(Codename).ExecuteAsync();
        var mappedByTheFill = CountedArticle.Mapped;
        var first = await client.GetItem<CountedArticle>(Codename).ExecuteAsync();
        var mappedByTheFirstHit = CountedArticle.Mapped - mappedByTheFill;
        for (var hit = 0; hit < 3; hit++)
        {
            var later = await client.GetItem<CountedArticle>(Codename).ExecuteAsync();
            Assert.True(later.IsCacheHit);
            Assert.Same(first.Value, later.Value);
        }

        Assert.True(first.IsCacheHit);
        Assert.Equal(TitleV1, first.Value.Elements.Title);
        Assert.Equal(1, mappedByTheFirstHit);
        Assert.Equal(mappedByTheFill + 1, CountedArticle.Mapped);
    }

    [Fact]
    public async Task ListingHits_ShareTheirItems()
    {
        using var manager = NewManager();
        using var client = CreateClient(manager, new Origin(await ReadFixtureAsync("articles_sharing_a_linked_item.json")));

        await client.GetItems<Article>().ExecuteAsync();
        var first = await client.GetItems<Article>().ExecuteAsync();
        var second = await client.GetItems<Article>().ExecuteAsync();

        Assert.True(first.IsCacheHit);
        Assert.True(second.IsCacheHit);
        Assert.Same(first.Value.Items, second.Value.Items);
    }

    [Fact]
    public async Task ClientsWithDifferentAssetDomains_EachGetTheirOwnUrl()
    {
        await using var provider = await BuildTwoClientsAsync(
            a => a.CustomAssetDomain = "https://a.example",
            b => b.CustomAssetDomain = "https://b.example");

        var (a, b) = await TakeTurnsAsync(provider);

        Assert.All(a, url => Assert.StartsWith("https://a.example/", url, StringComparison.Ordinal));
        Assert.All(b, url => Assert.StartsWith("https://b.example/", url, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ClientsWithDifferentRenditionPresets_EachGetTheirOwnUrl()
    {
        await using var provider = await BuildTwoClientsAsync(
            a => a.DefaultRenditionPreset = "default",
            _ => { });

        var (a, b) = await TakeTurnsAsync(provider);

        Assert.All(a, url => Assert.EndsWith(".jpg?w=200&h=150&fit=clip&rect=7,23,300,200", url, StringComparison.Ordinal));
        Assert.All(b, url => Assert.EndsWith(".jpg", url, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ListingHits_OfClientsWithDifferentRenditionPresets_KeepTheirOwnUrls()
    {
        var item = JsonNode.Parse(await ReadFixtureAsync("coffee_beverages_explained.json"))!;
        var listing = new JsonObject
        {
            ["items"] = new JsonArray(item["item"]!.DeepClone()),
            ["modular_content"] = item["modular_content"]!.DeepClone(),
            ["pagination"] = new JsonObject { ["skip"] = 0, ["limit"] = 0, ["count"] = 1, ["next_page"] = "" },
        };
        await using var provider = await BuildTwoClientsAsync(a => a.DefaultRenditionPreset = "default", _ => { }, listing.ToJsonString());

        await UrlAsync("a");

        Assert.EndsWith("&rect=7,23,300,200", await UrlAsync("a"), StringComparison.Ordinal);
        Assert.EndsWith(".jpg", await UrlAsync("b"), StringComparison.Ordinal);

        async Task<string> UrlAsync(string client)
        {
            var result = await provider.GetRequiredKeyedService<IDeliveryClient>(client).GetItems<Article>().ExecuteAsync();
            return Assert.Single(result.Value.Items).Elements.TeaserImage!.First().Url;
        }
    }

    [Fact]
    public async Task ClientsWithDifferentTypeProviders_EachGetTheirOwnLinkedItemTypes()
    {
        var origin = new Origin(await ReadFixtureAsync("onroast_recursive_linked_items.json"));
        using var manager = NewManager();
        using var typed = CreateClient(manager, origin);
        using var untyped = CreateClient(manager, origin, new CallbackTypeProvider(_ => null));

        await typed.GetItem<Article>(LinkingCodename).ExecuteAsync();

        for (var turn = 0; turn < 2; turn++)
        {
            Assert.All(await LinkedAsync(typed), item => Assert.IsAssignableFrom<IEmbeddedContent<Article>>(item));
            Assert.All(await LinkedAsync(untyped), item => Assert.IsNotAssignableFrom<IEmbeddedContent<Article>>(item));
        }

        static async Task<IReadOnlyList<IEmbeddedContent>> LinkedAsync(IDeliveryClient client)
        {
            var linked = (await HitAsync(client, LinkingCodename)).Value.Elements.RelatedArticles!.ToList();
            Assert.NotEmpty(linked);
            return linked;
        }
    }

    [Fact]
    public async Task ModelsReadingOneEntry_EachGetTheirOwnType()
    {
        var origin = new Origin(await ReadFixtureAsync("coffee_beverages_explained.json"));
        using var manager = NewManager();
        using var client = CreateClient(manager, origin);
        await client.GetItem<Article>(Codename).ExecuteAsync();

        for (var turn = 0; turn < 2; turn++)
        {
            Assert.Equal(TitleV1, (await HitAsync(client)).Value.Elements.Title);
            var dynamicHit = await client.GetItem<IDynamicElements>(Codename).ExecuteAsync();
            Assert.True(dynamicHit.IsCacheHit);
            Assert.True(dynamicHit.Value.Elements.ContainsKey("title"));
        }

        Assert.Equal(1, origin.RequestCount);
    }

    [Fact]
    public async Task OptionChangedAtRuntime_ReachesTheNextHit()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
        configuration["EnvironmentId"] = _environmentId;
        configuration["CustomAssetDomain"] = "https://before.example";
        var origin = new Origin(await ReadFixtureAsync("coffee_beverages_explained.json"));
        using var manager = NewManager();
        var services = new ServiceCollection();
        services.AddDeliveryClient(delivery =>
        {
            delivery.Options.Bind(configuration);
            delivery.HttpClient.ConfigurePrimaryHttpMessageHandler(() => origin);
            delivery.UseCacheManager(_ => manager);
        });
        await using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IDeliveryClient>();
        await client.GetItem<Article>(Codename).ExecuteAsync();
        Assert.StartsWith("https://before.example/", TeaserUrl(await HitAsync(client)), StringComparison.Ordinal);

        configuration["CustomAssetDomain"] = "https://after.example";
        configuration.Reload();

        Assert.StartsWith("https://after.example/", TeaserUrl(await HitAsync(client)), StringComparison.Ordinal);
    }

    [Fact]
    public void Payload_KeepsOnlyTheLatestKey_AndTheFirstValueForIt()
    {
        var payload = new CachedRawItemsPayload { ItemsJson = [], ModularContentJson = new Dictionary<string, string>() };
        var before = new RestoreKey(typeof(Article), null!, "before", null);
        var after = before with { DefaultRenditionPreset = "after" };

        Assert.Equal("first", payload.KeepRestored(before, "first"));
        Assert.Equal("first", payload.KeepRestored(before, "second"));
        Assert.Equal("third", payload.KeepRestored(after, "third"));

        Assert.False(payload.TryGetRestored<string>(before, out _));
        Assert.True(payload.TryGetRestored<string>(after, out var kept));
        Assert.Equal("third", kept);
    }

    [Fact]
    public async Task SimultaneousFirstHits_GetOneInstance()
    {
        var origin = new Origin(await ReadFixtureAsync("onroast_recursive_linked_items.json"));
        using var manager = NewManager();
        using var filler = CreateClient(manager, origin);
        await filler.GetItem<Article>(LinkingCodename).ExecuteAsync();

        using var bothHydrating = new Barrier(2);
        var lookups = 0;
        using var client = CreateClient(manager, origin, new CallbackTypeProvider(codename =>
        {
            if (Interlocked.Increment(ref lookups) <= 2)
                Assert.True(bothHydrating.SignalAndWait(Limit));
            return new GeneratedTypeProvider().GetType(codename);
        }));

        var hits = await Task.WhenAll(
            Task.Run(() => HitAsync(client, LinkingCodename)),
            Task.Run(() => HitAsync(client, LinkingCodename)));

        Assert.True(lookups >= 2);
        Assert.Same(hits[0].Value, hits[1].Value);
        Assert.Same(hits[0].Value, (await HitAsync(client, LinkingCodename)).Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InterruptedHydration_IsNotKept(bool canceled)
    {
        var origin = new Origin(await ReadFixtureAsync("onroast_recursive_linked_items.json"));
        using var manager = NewManager();
        using var filler = CreateClient(manager, origin);
        await filler.GetItem<Article>(LinkingCodename).ExecuteAsync();

        using var cancellation = new CancellationTokenSource();
        var interruptions = 0;
        using var client = CreateClient(manager, origin, new CallbackTypeProvider(codename =>
        {
            if (Interlocked.Increment(ref interruptions) == 1)
            {
                if (!canceled)
                    throw new InvalidOperationException("The provider failed.");
                cancellation.Cancel();
            }

            return new GeneratedTypeProvider().GetType(codename);
        }));

        var interrupted = await Record.ExceptionAsync(async () =>
            Assert.True((await client.GetItem<Article>(LinkingCodename).ExecuteAsync(cancellation.Token)).IsSuccess));
        Assert.NotNull(interrupted);
        Assert.Equal(1, interruptions);

        var hit = await HitAsync(client, LinkingCodename);

        Assert.Equal(2, hit.Value.Elements.RelatedArticles!.Count());
        Assert.NotNull(hit.Value.Elements.TeaserImage);
        Assert.Equal(1, origin.RequestCount);
    }

    [Theory]
    [InlineData("invalidate")]
    [InlineData("purge")]
    [InlineData("expire")]
    [InlineData("eager refresh")]
    public async Task ReplacedEntry_TakesItsRestoredValueWithIt(string replacement)
    {
        var body = await ReadFixtureAsync("coffee_beverages_explained.json");
        var origin = new Origin(body);
        using var manager = NewManager(options: new DeliveryCacheOptions
        {
            DefaultExpiration = replacement is "expire" ? TimeSpan.FromMilliseconds(50) : TimeSpan.FromHours(1),
            EagerRefreshThreshold = replacement is "eager refresh" ? 0.000001f : 0,
        });
        using var client = CreateClient(manager, origin);
        var old = await ReadUntilAsync(client, result => result.IsCacheHit);
        Assert.Equal(TitleV1, old.Value.Elements.Title);

        origin.Body = body.Replace(TitleV1, TitleV2, StringComparison.Ordinal);
        switch (replacement)
        {
            case "invalidate":
                Assert.True(await manager.InvalidateAsync([$"item_{Codename}"]));
                break;
            case "purge":
                Assert.True(await manager.PurgeAsync());
                break;
        }

        await ReadUntilAsync(client, result => result.IsCacheHit && result.Value.Elements.Title == TitleV2);
        Assert.Equal(TitleV1, old.Value.Elements.Title);
    }

    [Fact]
    public async Task FailSafe_ServesTheStaleContent_UntilTheOriginAnswers()
    {
        var body = await ReadFixtureAsync("coffee_beverages_explained.json");
        var origin = new Origin(body);
        using var manager = NewManager(options: new DeliveryCacheOptions
        {
            DefaultExpiration = TimeSpan.FromMilliseconds(50),
            IsFailSafeEnabled = true,
            FailSafeThrottleDuration = TimeSpan.FromMilliseconds(10),
        });
        using var client = CreateClient(manager, origin);
        await ReadUntilAsync(client, result => result.IsCacheHit);

        origin.Status = HttpStatusCode.ServiceUnavailable;
        var stale = await ReadUntilAsync(client, result => result.ResponseSource is ResponseSource.FailSafe);
        Assert.Equal(TitleV1, stale.Value.Elements.Title);

        origin.Body = body.Replace(TitleV1, TitleV2, StringComparison.Ordinal);
        origin.Status = HttpStatusCode.OK;
        await ReadUntilAsync(client, result => result.ResponseSource is ResponseSource.Cache && result.Value.Elements.Title == TitleV2);
    }

    [Fact]
    public async Task SecondNode_ReadsTheDistributedCopy_AndRestoresItsOwnValue()
    {
        var origin = new Origin(await ReadFixtureAsync("coffee_beverages_explained.json"));
        var distributed = CacheManagerTestHelpers.NewDistributedCache();
        using var managerA = NewManager(distributed);
        using var managerB = NewManager(distributed);
        using var nodeA = CreateClient(managerA, origin);
        using var nodeB = CreateClient(managerB, origin);

        await nodeA.GetItem<Article>(Codename).ExecuteAsync();
        var onA = await HitAsync(nodeA);
        var onB = await HitAsync(nodeB);

        Assert.Equal(1, origin.RequestCount);
        Assert.NotSame(onA.Value, onB.Value);
        Assert.Equal(TitleV1, onB.Value.Elements.Title);
        Assert.Same(onB.Value, (await HitAsync(nodeB)).Value);
    }

    [Fact]
    public async Task ListingHit_FetchesTheNextPageThroughItsOwnClient()
    {
        var firstPage = (await ReadFixtureAsync("articles_sharing_a_linked_item.json"))
            .Replace("\"next_page\": \"\"", "\"next_page\": \"https://deliver.kontent.ai/next\"", StringComparison.Ordinal);
        var originA = new Origin(firstPage);
        var originB = new Origin(firstPage);
        using var manager = NewManager();
        var services = new ServiceCollection();
        services.AddSingleton<ITypeProvider, GeneratedTypeProvider>();
        AddNamedClient(services, "a", originA, manager);
        AddNamedClient(services, "b", originB, manager);
        await using var provider = services.BuildServiceProvider();
        var a = provider.GetRequiredKeyedService<IDeliveryClient>("a");
        var b = provider.GetRequiredKeyedService<IDeliveryClient>("b");

        await a.GetItems<Article>().ExecuteAsync();
        var hitA = await a.GetItems<Article>().ExecuteAsync();
        var hitB = await b.GetItems<Article>().ExecuteAsync();
        Assert.Same(hitA.Value.Items, hitB.Value.Items);
        Assert.Equal(0, originB.RequestCount);

        Assert.True((await hitB.Value.FetchNextPageAsync())!.IsSuccess);

        Assert.Equal(1, originA.RequestCount);
        Assert.Equal(1, originB.RequestCount);
    }

    [Fact]
    public async Task AutoClone_GivesEveryHitItsOwnInstance()
    {
        var origin = new Origin(await ReadFixtureAsync("coffee_beverages_explained.json"));
        using var manager = NewManager(options: new DeliveryCacheOptions()
            .ConfigureFusionCache(fusion => fusion.DefaultEntryOptions.EnableAutoClone = true));
        using var client = CreateClient(manager, origin);

        await client.GetItem<Article>(Codename).ExecuteAsync();
        var first = await HitAsync(client);
        var second = await HitAsync(client);

        Assert.NotSame(first.Value, second.Value);
        Assert.Equal(TitleV1, second.Value.Elements.Title);
        Assert.Equal(1, origin.RequestCount);
    }

    /// <summary>Two clients of one container over one manager, so that nothing but their options tells them apart.</summary>
    private async Task<ServiceProvider> BuildTwoClientsAsync(Action<DeliveryOptions> a, Action<DeliveryOptions> b, string? body = null)
    {
        var origin = new Origin(body ?? await ReadFixtureAsync("coffee_beverages_explained.json"));
        var manager = NewManager();
        var services = new ServiceCollection();
        services.AddSingleton<ITypeProvider>(new GeneratedTypeProvider());
        AddNamedClient(services, "a", origin, manager, a);
        AddNamedClient(services, "b", origin, manager, b);
        return services.BuildServiceProvider();
    }

    /// <summary>Fills the entry through client a, then reads it through both in turn.</summary>
    private static async Task<(IReadOnlyList<string> A, IReadOnlyList<string> B)> TakeTurnsAsync(IServiceProvider provider)
    {
        var a = provider.GetRequiredKeyedService<IDeliveryClient>("a");
        var b = provider.GetRequiredKeyedService<IDeliveryClient>("b");
        List<string> urlsOfA = [TeaserUrl(await a.GetItem<Article>(Codename).ExecuteAsync())];
        List<string> urlsOfB = [];
        for (var turn = 0; turn < 2; turn++)
        {
            urlsOfA.Add(TeaserUrl(await HitAsync(a)));
            urlsOfB.Add(TeaserUrl(await HitAsync(b)));
        }

        return (urlsOfA, urlsOfB);
    }

    private void AddNamedClient(
        IServiceCollection services,
        string name,
        Origin origin,
        IDeliveryCacheManager manager,
        Action<DeliveryOptions>? configure = null)
        => services.AddDeliveryClient(name, delivery =>
        {
            delivery.Options.Configure(options =>
            {
                options.EnvironmentId = _environmentId;
                configure?.Invoke(options);
            });
            delivery.HttpClient.ConfigurePrimaryHttpMessageHandler(() => origin);
            delivery.UseCacheManager(_ => manager);
        });

    private DeliveryClient CreateClient(IDeliveryCacheManager manager, Origin origin, ITypeProvider? typeProvider = null)
        => DeliveryClient.Create(
            new DeliveryOptions { EnvironmentId = _environmentId, EnableResilience = false },
            delivery =>
            {
                delivery.HttpClient.ConfigurePrimaryHttpMessageHandler(() => origin);
                delivery.Services.AddSingleton(typeProvider ?? new GeneratedTypeProvider());
                delivery.UseCacheManager(_ => manager);
            });

    private FusionCacheManager NewManager(IDistributedCache? distributed = null, DeliveryCacheOptions? options = null)
        => FusionCacheManager.CreateHybrid(
            distributed ?? CacheManagerTestHelpers.NewDistributedCache(), options ?? new DeliveryCacheOptions(), environmentId: _environmentId);

    private static async Task<IDeliveryResult<IContentItem<Article>>> HitAsync(IDeliveryClient client, string codename = Codename)
    {
        var result = await client.GetItem<Article>(codename).ExecuteAsync();
        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.True(result.IsCacheHit);
        return result;
    }

    private static async Task<IDeliveryResult<IContentItem<Article>>> ReadUntilAsync(
        IDeliveryClient client,
        Func<IDeliveryResult<IContentItem<Article>>, bool> reached)
    {
        using var timeout = new CancellationTokenSource(Limit);
        while (true)
        {
            var result = await client.GetItem<Article>(Codename).ExecuteAsync(timeout.Token);
            if (reached(result))
                return result;
            await Task.Yield();
        }
    }

    private static string TeaserUrl(IDeliveryResult<IContentItem<Article>> result)
        => result.Value.Elements.TeaserImage!.Single().Url;

    private static Task<string> ReadFixtureAsync(string fixture) =>
        File.ReadAllTextAsync(Path.Combine(Environment.CurrentDirectory, "Fixtures", "DeliveryClient", fixture));

    /// <summary>Counts how often its title is mapped: once per hydration.</summary>
    private sealed class CountedArticle
    {
        private static int _mapped;

        public static int Mapped => Volatile.Read(ref _mapped);

        [JsonPropertyName("title")]
        public string? Title
        {
            get;
            init
            {
                field = value;
                Interlocked.Increment(ref _mapped);
            }
        }
    }

    private sealed class CallbackTypeProvider(Func<string, Type?> getType) : ITypeProvider
    {
        public Type? GetType(string contentType) => getType(contentType);

        public string? GetCodename(Type contentType) => new GeneratedTypeProvider().GetCodename(contentType);
    }

    private sealed class Origin(string body) : HttpMessageHandler
    {
        private int _requestCount;

        public string Body { get; set; } = body;

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public int RequestCount => Volatile.Read(ref _requestCount);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _requestCount);
            return Task.FromResult(new HttpResponseMessage(Status)
            {
                Content = new StringContent(Body, Encoding.UTF8, "application/json"),
                RequestMessage = request,
            });
        }
    }
}
