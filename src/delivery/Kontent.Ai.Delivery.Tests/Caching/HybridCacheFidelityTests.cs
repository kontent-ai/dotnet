using System.Net;
using System.Text;
using AwesomeAssertions;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Caching;
using Kontent.Ai.Delivery.ContentTypes;
using Kontent.Ai.Delivery.ContentTypes.Element;
using Kontent.Ai.Delivery.Generated;
using Kontent.Ai.Delivery.SharedModels;
using Kontent.Ai.Delivery.Tests.Models.ContentTypes;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.Caching;

/// <summary>
/// The distributed tier stores a serialized copy, so a hit off it is only as good as the round trip.
/// Content type elements are the one polymorphic shape that travels through it: a serializer that writes
/// them by their declared type drops the taxonomy group and the multiple-choice options without failing,
/// and the reader gets a base element that a consumer's cast to <see cref="ITaxonomyElement"/> rejects.
/// <para>
/// Two managers over one <see cref="IDistributedCache"/> stand in for two nodes, which is what forces the
/// read to come off L2 - the writing node answers from its own memory tier and would never notice.
/// </para>
/// </summary>
public class HybridCacheFidelityTests
{
    private readonly IDistributedCache _distributedCache;

    public HybridCacheFidelityTests()
    {
        var services = new ServiceCollection();
        services.AddDistributedMemoryCache();
        _distributedCache = services.BuildServiceProvider().GetRequiredService<IDistributedCache>();
    }

    private FusionCacheManager Node() => FusionCacheManager.CreateHybrid(
        _distributedCache,
        new DeliveryCacheOptions { DefaultExpiration = TimeSpan.FromMinutes(5) });

    [Fact]
    public async Task CachedContentType_KeepsTaxonomyAndMultipleChoiceData_WhenReadByAnotherNode()
    {
        var response = TypeListing();

        using var writer = Node();
        var miss = await writer.GetOrSetAsync(
            "types_fidelity",
            _ => Task.FromResult<CacheEntry<DeliveryTypeListingResponse>?>(
                new CacheEntry<DeliveryTypeListingResponse>(response, ["types"])));

        using var reader = Node();
        var hit = await reader.GetOrSetAsync(
            "types_fidelity",
            _ => Task.FromResult<CacheEntry<DeliveryTypeListingResponse>?>(null));

        Assert.True(miss!.FromFactory);
        Assert.NotNull(hit);
        Assert.False(hit.FromFactory);

        var elements = ((IContentType)hit.Value.Types[0]).Elements;

        var taxonomy = Assert.IsAssignableFrom<ITaxonomyElement>(elements["category"]);
        Assert.Equal("categories", taxonomy.TaxonomyGroup);

        var multipleChoice = Assert.IsAssignableFrom<IMultipleChoiceElement>(elements["rating"]);
        Assert.Equal(["good", "bad"], multipleChoice.Options.Select(o => o.Codename));

        // The plain element still round-trips, including the codename the dictionary key carries.
        var text = elements["title"];
        Assert.Equal("text", text.Type);
        Assert.Equal("Title", text.Name);
        Assert.Equal("title", text.Codename);
    }

    // The key is recorded: one that changes between releases leaves every stored entry unreachable.
    [Fact]
    public async Task QueryWithARepeatedFilterKey_IsSentInOrder_AndServedToAnotherNodeUnderItsRecordedKey()
    {
        const string environmentId = "11111111-2222-3333-4444-555555555555";
        var requests = new List<string>();
        var http = new MockHttpMessageHandler();
        http.When($"https://deliver.kontent.ai/{environmentId}/types").Respond(request =>
        {
            requests.Add(request.RequestUri!.PathAndQuery);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"types":[],"pagination":{"skip":0,"limit":0,"count":0,"next_page":""}}""", Encoding.UTF8, "application/json")
            };
        });

        var miss = await QueryFromNewNodeAsync();
        var hit = await QueryFromNewNodeAsync();

        Assert.True(miss.IsSuccess);
        Assert.False(miss.IsCacheHit);
        Assert.True(hit.IsCacheHit);
        Assert.Equal([$"/{environmentId}/types?system.name%5Beq%5D=b&system.codename%5Beq%5D=x%20%26%20y&system.name%5Beq%5D=a"], requests);
        Assert.NotNull(await _distributedCache.GetAsync($"{environmentId}:v1:types:filters=rgYI3kruw13e"));

        async Task<IDeliveryResult<IDeliveryTypeListingResponse>> QueryFromNewNodeAsync()
        {
            await using var client = DeliveryClient.Create(d =>
            {
                d.Options.Configure(o => o.EnvironmentId = environmentId);
                d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => http);
                d.Services.AddSingleton(_distributedCache);
                d.UseHybridCache();
            });

            return await client.GetTypes()
                .Where(f => f.System("name").IsEqualTo("b").System("codename").IsEqualTo("x & y").System("name").IsEqualTo("a"))
                .ExecuteAsync();
        }
    }

    private static DeliveryTypeListingResponse TypeListing() => new()
    {
        Pagination = new Pagination { Skip = 0, Limit = 10, Count = 1, NextPageUrl = string.Empty },
        Types =
        [
            new ContentType
            {
                System = new ContentTypeSystemAttributes
                {
                    Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                    Name = "Article",
                    Codename = "article",
                    LastModified = new DateTime(2026, 8, 10, 12, 0, 0, DateTimeKind.Utc)
                },
                Elements = new Dictionary<string, ContentElement>
                {
                    ["title"] = new ContentElement { Type = "text", Name = "Title", Codename = "title" },
                    ["category"] = new TaxonomyElement
                    {
                        Type = "taxonomy",
                        Name = "Category",
                        Codename = "category",
                        TaxonomyGroup = "categories"
                    },
                    ["rating"] = new MultipleChoiceElement
                    {
                        Type = "multiple_choice",
                        Name = "Rating",
                        Codename = "rating",
                        Options =
                        [
                            new MultipleChoiceOption { Name = "Good", Codename = "good" },
                            new MultipleChoiceOption { Name = "Bad", Codename = "bad" }
                        ]
                    }
                }
            }
        ]
    };

    [Fact]
    public async Task TwoEnvironmentsSharingOneCache_DoNotSeeEachOthersEntries()
    {
        // The key is built from query parameters, so "the item article" hashes the same for every
        // environment. Sharing one Redis between apps pointing at different environments then serves one
        // app the other's content - the environment has to be part of the key, not just the query.
        var options = new DeliveryCacheOptions { DefaultExpiration = TimeSpan.FromMinutes(5) };
        using var production = FusionCacheManager.CreateHybrid(_distributedCache, options, environmentId: "11111111-1111-1111-1111-111111111111");
        using var staging = FusionCacheManager.CreateHybrid(_distributedCache, options, environmentId: "22222222-2222-2222-2222-222222222222");

        var fromProduction = await production.GetOrSetAsync(
            "items:article",
            _ => Task.FromResult<CacheEntry<string>?>(new CacheEntry<string>("production copy", [])));

        var fromStaging = await staging.GetOrSetAsync(
            "items:article",
            _ => Task.FromResult<CacheEntry<string>?>(new CacheEntry<string>("staging copy", [])));

        fromProduction!.Value.Should().Be("production copy");
        fromStaging!.Value.Should().Be("staging copy");
        fromStaging.FromFactory.Should().BeTrue("staging must miss rather than read production's entry");
    }

    [Theory]
    [InlineData("on_roasts", "onroast_recursive_linked_items.json")]
    [InlineData("tasting_at_home", "rich_text_all_blocks.json")]
    [InlineData("brazil_natural_barra_grande", "brazil_natural_barra_grande.json")] // no linked items
    public async Task ItemHit_EqualsTheUncachedResult_ForTheWholeGraph(string codename, string fixture)
    {
        var env = Guid.NewGuid().ToString();
        using var mock = new MockHttpMessageHandler();
        var request = mock.When($"https://deliver.kontent.ai/{env}/items/{codename}")
            .Respond("application/json", await ReadFixtureAsync(fixture));

        var uncached = await CreateClient(env, mock).GetItem<Article>(codename).ExecuteAsync();
        var cachingClient = CreateClient(env, mock, d => d.UseHybridCache());
        var miss = await cachingClient.GetItem<Article>(codename).ExecuteAsync();
        var hit = await cachingClient.GetItem<Article>(codename).ExecuteAsync();

        Assert.True(uncached.IsSuccess);
        Assert.False(miss.IsCacheHit);
        Assert.True(hit.IsCacheHit);
        Assert.Equal(2, mock.GetMatchCount(request));
        AssertSameGraph(uncached.Value, hit.Value);
    }

    [Fact]
    public async Task ListingHit_EqualsTheUncachedResult_ForTheWholeGraph()
    {
        var env = Guid.NewGuid().ToString();
        using var mock = new MockHttpMessageHandler();
        var request = mock.When($"https://deliver.kontent.ai/{env}/items")
            .Respond("application/json", await ReadFixtureAsync("articles_sharing_a_linked_item.json"));

        var uncached = await CreateClient(env, mock).GetItems<Article>().ExecuteAsync();
        var cachingClient = CreateClient(env, mock, d => d.UseHybridCache());
        var miss = await cachingClient.GetItems<Article>().ExecuteAsync();
        var hit = await cachingClient.GetItems<Article>().ExecuteAsync();

        Assert.True(uncached.IsSuccess);
        Assert.False(miss.IsCacheHit);
        Assert.True(hit.IsCacheHit);
        Assert.Equal(2, mock.GetMatchCount(request));
        Assert.Equal(2, uncached.Value.Items.Count);
        Assert.Equal(
            "https://assets.example.com/860db85c-83ae-5eb8-bea7-4f29527001b0/15074dc6-dedc-5696-8499-e397ad04a47b/brewing.jpg?w=600&h=300&fit=clip&rect=0,0,1200,600",
            Assert.Single(uncached.Value.Items[0].Elements.TeaserImage!).Url);
        AssertSameGraph(uncached.Value.Items, hit.Value.Items);
        AssertSameGraph(uncached.Value.Pagination, hit.Value.Pagination);
    }

    // Runtime types, because linked items and rich text blocks are declared by interfaces that hide their members.
    private static void AssertSameGraph<T>(T expected, T actual) =>
        actual.Should().BeEquivalentTo(expected, options => options
            .PreferringRuntimeMemberTypes()
            .WithStrictOrdering()
            .IgnoringCyclicReferences()
            .AllowingInfiniteRecursion());

    private IDeliveryClient CreateClient(
        string environmentId,
        MockHttpMessageHandler mock,
        Action<IDeliveryClientBuilder>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(_distributedCache);
        services.AddSingleton<ITypeProvider, GeneratedTypeProvider>();
        var options = new DeliveryOptions
        {
            EnvironmentId = environmentId,
            DefaultRenditionPreset = "default",
            CustomAssetDomain = "https://assets.example.com"
        };
        services.AddDeliveryClient(options, d =>
        {
            d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mock);
            configure?.Invoke(d);
        });
        return services.BuildServiceProvider().GetRequiredService<IDeliveryClient>();
    }

    private static Task<string> ReadFixtureAsync(string fixture) =>
        File.ReadAllTextAsync(Path.Combine(Environment.CurrentDirectory, "Fixtures", "DeliveryClient", fixture));
}
