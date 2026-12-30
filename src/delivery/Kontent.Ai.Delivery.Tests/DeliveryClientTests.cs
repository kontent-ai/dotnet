using System.Net;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Generated;
using Kontent.Ai.Delivery.Tests.Models.ContentTypes;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests;

public class DeliveryClientTests
{
    private readonly Guid _guid = Guid.NewGuid();
    private string BaseUrl => $"https://deliver.kontent.ai/{_guid}";

    private IDeliveryClient CreateClient(MockHttpMessageHandler mockHttp, DeliveryOptions? options = null)
    {
        var services = new ServiceCollection();
        var opts = options ?? new DeliveryOptions { EnvironmentId = _guid.ToString() };
        services.AddSingleton<ITypeProvider, GeneratedTypeProvider>();
        services.AddDeliveryClient(opts, d => d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mockHttp));
        return services.BuildServiceProvider().GetRequiredService<IDeliveryClient>();
    }

    [Fact]
    public async Task GetItem_StronglyTyped_Succeeds()
    {
        var client = CreateClient(await RespondWithAsync("/items/coffee_beverages_explained", "coffee_beverages_explained.json"));

        var result = await client.GetItem<Article>("coffee_beverages_explained").ExecuteAsync();

        // Result metadata
        Assert.True(result.IsSuccess);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.False(string.IsNullOrEmpty(result.RequestUrl));

        // System info
        Assert.Equal("coffee_beverages_explained", result.Value.System.Codename);
        Assert.Equal("en-US", result.Value.System.Language);
        Assert.Equal("article", result.Value.System.Type);

        var elements = result.Value.Elements;

        // Text elements
        Assert.Equal("Coffee Beverages Explained", elements.Title);
        Assert.False(string.IsNullOrEmpty(elements.Summary));
        Assert.False(string.IsNullOrEmpty(elements.MetaDescription));
        Assert.False(string.IsNullOrEmpty(elements.MetaKeywords));

        // URL slug element
        Assert.Equal("coffee-beverages-explained", elements.UrlPattern);

        // Date/time element
        Assert.NotNull(elements.PostDate);
        Assert.Equal(new DateTime(2014, 11, 18, 0, 0, 0, DateTimeKind.Utc), elements.PostDate.Value);

        // Asset element
        Assert.NotNull(elements.TeaserImage);
        var asset = elements.TeaserImage.First();
        Assert.Equal("coffee-beverages-explained-1080px.jpg", asset.Name);
        Assert.Equal("image/jpeg", asset.Type);
        Assert.Equal(800, asset.Width);
        Assert.Equal(600, asset.Height);
        Assert.False(string.IsNullOrEmpty(asset.Url));

        // Taxonomy element
        Assert.NotNull(elements.Personas);
        var taxonomyTerm = elements.Personas.First();
        Assert.Equal("coffee_lover", taxonomyTerm.Codename);
        Assert.Equal("Coffee lover", taxonomyTerm.Name);

        // Rich text element - RichTextContent is a List<IRichTextBlock>
        Assert.NotNull(elements.BodyCopy);
        Assert.NotEmpty(elements.BodyCopy);

        // Modular content (linked items) element - empty in this fixture
        Assert.NotNull(elements.RelatedArticles);

        // The fixture's assets sit in asset elements, which carry no asset id; see the caching guide's asset event pattern.
        Assert.Superset(
            new HashSet<string> { "item_coffee_beverages_explained", "item_americano", "item_how_to_make_a_cappuccino", "taxonomy_personas" },
            result.DependencyKeys!.ToHashSet());
        Assert.DoesNotContain(result.DependencyKeys!, key => key.StartsWith("asset_", StringComparison.Ordinal));
    }

    [Fact]
    public async Task GetItems_ExposesDependencyKeys_WithListScope()
    {
        var client = CreateClient(await RespondWithAsync("/items", "items.json"));

        var result = await client.GetItems<Article>().ExecuteAsync();

        Assert.NotNull(result.DependencyKeys);
        var dependencyKeys = result.DependencyKeys;
        Assert.Contains(DeliveryCacheDependencies.ItemsListScope, dependencyKeys);
        Assert.Contains("item_article_1", dependencyKeys);
        Assert.Contains("item_article_2", dependencyKeys);
    }

    [Fact]
    public async Task GetItem_WhenRequestFails_DoesNotExposeDependencyKeys()
    {
        var mock = new MockHttpMessageHandler();
        mock.When($"{BaseUrl}/items/missing_article")
            .Respond(HttpStatusCode.NotFound, "application/json", """{"message":"Item not found","error_code":"not_found"}""");

        var client = CreateClient(mock);

        var result = await client.GetItem<Article>("missing_article").ExecuteAsync();

        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.NotFound, result.StatusCode);
        Assert.Null(result.DependencyKeys);
    }

    [Fact]
    public async Task GetContentElement_Succeeds()
    {
        var mock = new MockHttpMessageHandler();
        mock.When($"{BaseUrl}/types/article/elements/title")
            .Respond("application/json", "{\"type\":\"text\",\"name\":\"Title\",\"codename\":\"title\"}");

        var client = CreateClient(mock);
        var result = await client.GetContentElement("article", "title").ExecuteAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal("title", result.Value.Codename);
    }

    [Fact]
    public async Task StaleContentHeader_IsSurfaced()
    {
        var client = CreateClient(await RespondWithAsync(
            "/items/coffee_beverages_explained",
            "coffee_beverages_explained.json",
            [new("X-Stale-Content", "1")]));
        var result = await client.GetItem<IDynamicElements>("coffee_beverages_explained").ExecuteAsync();

        Assert.True(result.HasStaleContent);
    }

    [Fact]
    public async Task GetType_Succeeds()
    {
        var client = CreateClient(await RespondWithAsync("/types/article", "article.json"));

        var result = await client.GetType("article").ExecuteAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal("Article", result.Value.System.Name);
        Assert.Contains("type_article", result.DependencyKeys!);
    }

    [Fact]
    public async Task GetTypes_WithSkip_Succeeds()
    {
        var client = CreateClient(await RespondWithAsync("/types?skip=1", "types_accessory.json"));

        var result = await client.GetTypes().Skip(1).ExecuteAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(12, result.Value.Types.Count);
        Assert.Superset(
            new HashSet<string> { DeliveryCacheDependencies.TypesListScope, "type_accessory", "type_article" },
            result.DependencyKeys!.ToHashSet());
    }

    [Fact]
    public async Task GetTaxonomy_Succeeds()
    {
        var client = CreateClient(await RespondWithAsync("/taxonomies/personas", "taxonomies_personas.json"));

        var result = await client.GetTaxonomy("personas").ExecuteAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal("personas", result.Value.System.Codename);
        Assert.Equal(["coffee_expert", "coffee_enthusiast"], result.Value.Terms.Select(term => term.Codename));
        Assert.Equal(["barista", "cafe_owner"], result.Value.Terms[0].Terms.Select(term => term.Codename));
        Assert.Contains("taxonomy_personas", result.DependencyKeys!);
    }

    [Fact]
    public async Task GetTaxonomies_WithSkip_Succeeds()
    {
        var client = CreateClient(await RespondWithAsync("/taxonomies?skip=1", "taxonomies_multiple.json"));

        var result = await client.GetTaxonomies().Skip(1).ExecuteAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(["personas", "processing", "product_status"], result.Value.Taxonomies.Select(taxonomy => taxonomy.System.Codename));
        Assert.Superset(
            new HashSet<string> { DeliveryCacheDependencies.TaxonomiesListScope, "taxonomy_personas", "taxonomy_processing" },
            result.DependencyKeys!.ToHashSet());
    }

    [Fact]
    public async Task GetLanguages_WithSkip_Succeeds()
    {
        var client = CreateClient(await RespondWithAsync("/languages?skip=1", "languages.json"));

        var result = await client.GetLanguages().Skip(1).ExecuteAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(["default", "first_language", "second_language"], result.Value.Languages.Select(language => language.System.Codename));
    }

    [Fact]
    public async Task ItemsFeed_EnumerateAsync_Succeeds()
    {
        var client = CreateClient(await RespondWithAsync("/items-feed?system.type%5Beq%5D=article", "articles_feed.json"));

        var titles = new List<string?>();
        await foreach (var item in client.GetItemsFeed<Article>().Where(f => f.System("type").IsEqualTo("article")).EnumerateAsync())
        {
            titles.Add(item.Elements.Title);
        }

        Assert.Equal(6, titles.Count);
        Assert.Equal("Coffee Beverages Explained", titles[0]);
    }

    [Theory]
    [InlineData(ResponseSource.Cdn, "HIT")]
    [InlineData(ResponseSource.Cdn, "MISS, HIT")]
    [InlineData(ResponseSource.Cdn, "MISS", "BYPASS, HIT")]
    [InlineData(ResponseSource.Origin, "MISS")]
    [InlineData(ResponseSource.Origin, "MISS, MISS")]
    [InlineData(ResponseSource.Origin)]
    public async Task XCacheHeader_SetsResponseSource(ResponseSource expected, params string[] values)
    {
        var headers = values.Select(value => new KeyValuePair<string, string>("X-Cache", value));
        var client = CreateClient(await RespondWithAsync("/items/coffee_beverages_explained", "coffee_beverages_explained.json", headers));

        var result = await client.GetItem("coffee_beverages_explained").ExecuteAsync();

        Assert.True(result.IsSuccess);
        Assert.Equal(expected, result.ResponseSource);
        Assert.False(result.IsCacheHit);
    }

    [Fact]
    public async Task NamedClients_UseTheirOwnEnvironmentKeyAndRenditionPreset()
    {
        var otherEnvironment = Guid.NewGuid();
        var json = await ReadFixtureAsync("coffee_beverages_explained.json");
        var mock = new MockHttpMessageHandler();
        mock.When($"{BaseUrl}/items/coffee_beverages_explained")
            .With(request => request.Headers.Authorization is null)
            .Respond("application/json", json);
        mock.When($"https://preview-deliver.kontent.ai/{otherEnvironment}/items/coffee_beverages_explained")
            .WithHeaders("Authorization", "Bearer preview.api.key")
            .Respond("application/json", json);

        var services = new ServiceCollection();
        services.AddDeliveryClient("plain", d =>
        {
            d.Options.Configure(options => options.EnvironmentId = _guid.ToString());
            d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mock);
        });
        services.AddDeliveryClient("preview", d =>
        {
            d.Options.Configure(options =>
            {
                options.EnvironmentId = otherEnvironment.ToString();
                options.UsePreviewApi = true;
                options.PreviewApiKey = "preview.api.key";
                options.DefaultRenditionPreset = "default";
            });
            d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mock);
        });
        await using var provider = services.BuildServiceProvider();

        Assert.DoesNotContain("?", await GetTeaserUrlAsync("plain"), StringComparison.Ordinal);
        Assert.Contains("w=200&h=150&fit=clip&rect=7,23,300,200", await GetTeaserUrlAsync("preview"), StringComparison.Ordinal);

        async Task<string> GetTeaserUrlAsync(string name)
        {
            var client = provider.GetRequiredKeyedService<IDeliveryClient>(name);
            var result = await client.GetItem<Article>("coffee_beverages_explained").ExecuteAsync();
            Assert.True(result.IsSuccess, $"{name}: {result.Error?.Message}");
            return result.Value.Elements.TeaserImage!.First().Url;
        }
    }

    [Fact]
    public async Task DefaultRenditionPreset_AssetWithoutRenditions_UrlRemainsUnchanged()
    {
        var client = CreateClient(
            await RespondWithAsync("/items/coffee_processing_techniques", "../ContentLinkResolver/coffee_processing_techniques.json"),
            new DeliveryOptions { EnvironmentId = _guid.ToString(), DefaultRenditionPreset = "default" });

        var result = await client.GetItem<Article>("coffee_processing_techniques").ExecuteAsync();

        Assert.True(result.IsSuccess);
        var asset = result.Value.Elements.TeaserImage!.First();
        Assert.DoesNotContain("?", asset.Url, StringComparison.Ordinal);
        Assert.NotNull(asset.Renditions);
        Assert.Empty(asset.Renditions);
    }

    private static Task<string> ReadFixtureAsync(string name) =>
        File.ReadAllTextAsync(Path.Combine(Environment.CurrentDirectory, "Fixtures", "DeliveryClient", name));

    private async Task<MockHttpMessageHandler> RespondWithAsync(
        string pathAndQuery,
        string fixture,
        IEnumerable<KeyValuePair<string, string>>? headers = null)
    {
        var mock = new MockHttpMessageHandler();
        mock.When(BaseUrl + pathAndQuery).Respond(headers ?? [], "application/json", await ReadFixtureAsync(fixture));
        return mock;
    }
}
