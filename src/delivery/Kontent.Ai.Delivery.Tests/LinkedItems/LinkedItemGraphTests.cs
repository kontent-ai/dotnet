using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.ContentItems;
using Kontent.Ai.Delivery.ContentItems.RichText.Resolution;
using Kontent.Ai.Delivery.Generated;
using Kontent.Ai.Delivery.Tests.Models.ContentTypes;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.LinkedItems;

/// <summary>
/// The shape of the object graph a consumer walks: which references are the same instance, where a cycle closes,
/// and what a reference to an item the response does not carry becomes.
/// </summary>
public class LinkedItemGraphTests
{
    [Fact]
    public async Task GetItem_Typed_CycleClosesOnTheSameInstances()
    {
        var client = await CreateClientAsync("items/brewing_basics", "linked_items_cycle.json");

        var result = await client.GetItem<Article>("brewing_basics").ExecuteAsync();

        Assert.True(result.IsSuccess);
        AssertCycle(result.Value);
    }

    [Fact]
    public async Task GetItem_Dynamic_CycleClosesOnTheSameInstances()
    {
        var client = await CreateClientAsync("items/brewing_basics", "linked_items_cycle.json");

        var result = await client.GetItem("brewing_basics").ExecuteAsync();

        Assert.True(result.IsSuccess);
        AssertCycle(result.Value.Item);
    }

    // brewing_basics -> grind_size -> brewing_basics closes on the root;
    // grind_size -> water_temperature -> grind_size closes between two linked items.
    private static void AssertCycle(IContentItem root)
    {
        var grindSize = Assert.Single(Related(root));
        Assert.Equal("grind_size", grindSize.System.Codename);

        var grindSizeRelated = Related(grindSize);
        Assert.Equal(["brewing_basics", "water_temperature"], grindSizeRelated.Select(i => i.System.Codename));
        Assert.Same(root, grindSizeRelated[0]);

        Assert.Same(grindSize, Assert.Single(Related(grindSizeRelated[1])));
    }

    [Fact]
    public async Task GetItems_Typed_CycleThroughARootClosesOnThatRoot()
    {
        var client = await CreateClientAsync("items", "articles_sharing_a_linked_item.json");

        var result = await client.GetItems<Article>().ExecuteAsync();

        Assert.True(result.IsSuccess);
        AssertCycleThroughRoot(result.Value.Items[0]);
    }

    [Fact]
    public async Task GetItems_Dynamic_CycleThroughARootClosesOnThatRoot()
    {
        var client = await CreateClientAsync("items", "articles_sharing_a_linked_item.json");

        var result = await client.GetItems().ExecuteAsync();

        Assert.True(result.IsSuccess);
        AssertCycleThroughRoot(result.Value.Items[0]);
    }

    private static void AssertCycleThroughRoot(IContentItem root)
    {
        var linked = Assert.Single(Related(root));

        Assert.Equal("water_quality", linked.System.Codename);
        Assert.Same(root, Assert.Single(Related(linked)));
    }

    // One instance per codename and response, on every path that maps a page of items.
    [Fact]
    public async Task GetItems_Typed_LinkedItemSharedByTwoRoots_IsOneInstance()
    {
        var client = await CreateClientAsync("items", "articles_sharing_a_linked_item.json");

        var result = await client.GetItems<Article>().ExecuteAsync();

        Assert.True(result.IsSuccess);
        var (first, second) = SharedLinkedItem(result.Value.Items);
        Assert.Same(first, second);
    }

    [Fact]
    public async Task GetItems_Dynamic_LinkedItemSharedByTwoRoots_IsOneInstance()
    {
        var client = await CreateClientAsync("items", "articles_sharing_a_linked_item.json");

        var result = await client.GetItems().ExecuteAsync();

        Assert.True(result.IsSuccess);
        var (first, second) = SharedLinkedItem(result.Value.Items);
        Assert.Same(first, second);
    }

    [Fact]
    public async Task GetItemsFeed_Typed_LinkedItemSharedByTwoRoots_IsOneInstance()
    {
        var client = await CreateClientAsync("items-feed", "articles_sharing_a_linked_item.json");

        var result = await client.GetItemsFeed<Article>().ExecuteAsync();

        Assert.True(result.IsSuccess);
        var (first, second) = SharedLinkedItem(result.Value.Items);
        Assert.Same(first, second);
    }

    [Fact]
    public async Task GetItemsFeed_Dynamic_LinkedItemSharedByTwoRoots_IsOneInstance()
    {
        var client = await CreateClientAsync("items-feed", "articles_sharing_a_linked_item.json");

        var result = await client.GetItemsFeed().ExecuteAsync();

        Assert.True(result.IsSuccess);
        var (first, second) = SharedLinkedItem(result.Value.Items);
        Assert.Same(first, second);
    }

    [Fact]
    public async Task GetItems_Typed_HybridCacheHit_LinkedItemSharedByTwoRoots_IsOneInstance()
    {
        var client = await CreateClientAsync("items", "articles_sharing_a_linked_item.json", d => d.UseHybridCache());
        await client.GetItems<Article>().ExecuteAsync();

        var result = await client.GetItems<Article>().ExecuteAsync();

        Assert.Equal(ResponseSource.Cache, result.ResponseSource);
        var (first, second) = SharedLinkedItem(result.Value.Items);
        Assert.Same(first, second);
    }

    private static (IContentItem First, IContentItem Second) SharedLinkedItem(IReadOnlyList<IContentItem> roots)
    {
        Assert.Equal(["brewing_at_home", "cold_brew_at_home"], roots.Select(i => i.System.Codename));

        var first = Assert.Single(Related(roots[0]));
        var second = Assert.Single(Related(roots[1]));
        Assert.Equal("water_quality", first.System.Codename);
        Assert.Equal("water_quality", second.System.Codename);
        return (first, second);
    }

    // b -> x -> b, with a -> b: the cycle closes on the root b, and a links that same b, whichever root comes first.
    [Theory]
    [InlineData(false, "a", "b")]
    [InlineData(false, "b", "a")]
    [InlineData(true, "a", "b")]
    [InlineData(true, "b", "a")]
    public async Task GetItems_CycleThroughARootLinkedByAnotherRoot_ClosesOnThatRoot(bool dynamic, string firstRoot, string secondRoot)
    {
        var articles = new Dictionary<string, string>
        {
            ["a"] = ArticleJson("a", "b"),
            ["b"] = ArticleJson("b", "x"),
            ["x"] = ArticleJson("x", "b"),
        };
        var client = CreateClient("items", ListingJson([articles[firstRoot], articles[secondRoot]], articles));

        var roots = await GetItemsAsync(client, dynamic);

        Assert.Equal([firstRoot, secondRoot], roots.Select(root => root.System.Codename));
        var b = roots.Single(root => root.System.Codename == "b");
        Assert.Same(b, Assert.Single(Related(roots.Single(root => root.System.Codename == "a"))));
        var x = Assert.Single(Related(b));
        Assert.Equal("x", x.System.Codename);
        Assert.Same(b, Assert.Single(Related(x)));
    }

    // An untyped query leaves a root without a model dynamic, and a link has to find it as it finds any other item without one.
    [Fact]
    public async Task GetItems_Dynamic_RootWithoutAModelEmbeddedByAnotherRoot_IsThatRootAsDynamicElements()
    {
        const string embedding = """
            {
              "system": {
                "id": "3120ec15-a4a2-47ec-8ccd-c85ac8ac5ba5", "name": "a", "codename": "a", "language": "default", "type": "article",
                "collection": "default", "sitemap_locations": [], "last_modified": "2026-12-01T10:00:00Z", "workflow": "default", "workflow_step": "published"
              },
              "elements": {
                "body_copy": {
                  "type": "rich_text", "name": "Body copy", "images": {}, "links": {}, "modular_content": ["u"],
                  "value": "<object type=\"application/kenticocloud\" data-type=\"item\" data-rel=\"link\" data-codename=\"u\"></object>"
                }
              }
            }
            """;
        const string withoutModel = """
            {
              "system": {
                "id": "f4b3fc05-e988-4dae-9ac1-a94aba566474", "name": "u", "codename": "u", "language": "default", "type": "type_without_a_model",
                "collection": "default", "sitemap_locations": [], "last_modified": "2026-12-01T10:00:00Z", "workflow": "default", "workflow_step": "published"
              },
              "elements": { "title": { "type": "text", "name": "Title", "value": "Untyped" } }
            }
            """;
        var client = CreateClient("items", ListingJson([embedding, withoutModel], new Dictionary<string, string> { ["u"] = withoutModel }));

        var roots = await GetItemsAsync(client, dynamic: true);

        var body = ArticleOf(roots[0]).BodyCopy;
        Assert.Same(roots[1], Assert.Single(body.GetEmbeddedContent<DynamicElements>()));
        var resolver = new HtmlResolverBuilder()
            .WithContentResolver<DynamicElements>(content => content.Elements["title"].GetProperty("value").ToString())
            .Build();
        Assert.Equal("Untyped", await body.ToHtmlAsync(resolver));
    }

    // Without depth the response carries no modular content, and a link is resolved only from there.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetItems_WithoutModularContent_LinkToAnotherRoot_IsLeftOut(bool dynamic)
    {
        var client = CreateClient("items", ListingJson([ArticleJson("a", "b"), ArticleJson("b")], modularContent: []));

        var roots = await GetItemsAsync(client, dynamic);

        Assert.Equal(["a", "b"], roots.Select(root => root.System.Codename));
        Assert.Empty(Related(roots[0]));
    }

    // Each item links the next. The API repeats a linked root in modular_content, so a listing is one long chain at depth 1.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetItems_TwentyThousandRootsEachLinkingTheNext_AreMapped(bool dynamic)
    {
        var chain = Chain();
        var client = CreateClient("items", ListingJson(chain.Values, chain));

        var roots = await GetItemsAsync(client, dynamic);

        Assert.Equal(ChainLength, roots.Count);
        for (var i = 0; i < ChainLength - 1; i++)
            Assert.Same(roots[i + 1], Assert.Single(Related(roots[i])));
        Assert.Empty(Related(roots[^1]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetItem_ChainOfTwentyThousandLinkedItems_IsMapped(bool dynamic)
    {
        var chain = Chain();
        var client = CreateClient(
            "items/item_0",
            $$"""{ "item": {{chain["item_0"]}}, "modular_content": {{ObjectJson(chain.Skip(1))}} }""");

        IContentItem item = dynamic
            ? (await client.GetItem("item_0").ExecuteAsync()).Value.Item
            : (await client.GetItem<Article>("item_0").ExecuteAsync()).Value;

        var visited = new HashSet<IContentItem>(ReferenceEqualityComparer.Instance) { item };
        while (Related(item) is [var next])
        {
            Assert.True(visited.Add(next));
            item = next;
        }

        Assert.Equal(ChainLength, visited.Count);
        Assert.Equal($"item_{ChainLength - 1}", item.System.Codename);
    }

    private const int ChainLength = 20_000;

    private static Dictionary<string, string> Chain() => Enumerable.Range(0, ChainLength).ToDictionary(
        i => $"item_{i}",
        i => i < ChainLength - 1 ? ArticleJson($"item_{i}", $"item_{i + 1}") : ArticleJson($"item_{i}"));

    private static async Task<IReadOnlyList<IContentItem>> GetItemsAsync(IDeliveryClient client, bool dynamic)
    {
        if (dynamic)
        {
            var result = await client.GetItems().ExecuteAsync();
            Assert.True(result.IsSuccess, result.Error?.Message);
            return result.Value.Items;
        }

        var typed = await client.GetItems<Article>().ExecuteAsync();
        Assert.True(typed.IsSuccess, typed.Error?.Message);
        return typed.Value.Items;
    }

    private static string ListingJson(IEnumerable<string> items, IEnumerable<KeyValuePair<string, string>> modularContent) =>
        $$"""
        {
          "items": [{{string.Join(',', items)}}],
          "modular_content": {{ObjectJson(modularContent)}},
          "pagination": { "skip": 0, "limit": 0, "count": 0, "next_page": "" }
        }
        """;

    private static string ObjectJson(IEnumerable<KeyValuePair<string, string>> properties) =>
        "{" + string.Join(',', properties.Select(property => $"\"{property.Key}\":{property.Value}")) + "}";

    private static string ArticleJson(string codename, params string[] related) =>
        $$"""
        {
          "system": {
            "id": "{{Guid.NewGuid()}}", "name": "{{codename}}", "codename": "{{codename}}", "language": "default", "type": "article",
            "collection": "default", "sitemap_locations": [], "last_modified": "2026-12-01T10:00:00Z", "workflow": "default", "workflow_step": "published"
          },
          "elements": {
            "related_articles": { "type": "modular_content", "name": "Related articles", "value": [{{string.Join(',', related.Select(item => $"\"{item}\""))}}] }
          }
        }
        """;

    // coffee_processing_techniques links two items that the recorded response, read at depth 1, does not carry.
    [Fact]
    public async Task GetItem_Typed_LinkedItemsBeyondTheDepth_AreLeftOut()
    {
        var client = await CreateClientAsync("items/on_roasts", "on_roasts.json");

        var result = await client.GetItem<Article>("on_roasts").ExecuteAsync();

        Assert.True(result.IsSuccess);
        var related = Related(result.Value);
        Assert.Equal(["coffee_processing_techniques", "origins_of_arabica_bourbon"], related.Select(i => i.System.Codename));

        var processing = Assert.IsAssignableFrom<IEmbeddedContent<Article>>(related[0]);
        Assert.Equal("Coffee processing techniques", processing.Elements.Title);
        Assert.NotNull(processing.Elements.RelatedArticles);
        Assert.Empty(processing.Elements.RelatedArticles);
    }

    [Fact]
    public async Task GetItem_Typed_CycleThroughRichText_ClosesOnTheSameInstances()
    {
        var client = await CreateClientAsync("items/espresso", "rich_text_cycle.json");

        var result = await client.GetItem<Article>("espresso").ExecuteAsync();

        Assert.True(result.IsSuccess);
        AssertRichTextCycle(result.Value);
    }

    [Fact]
    public async Task GetItem_Dynamic_CycleThroughRichText_ClosesOnTheSameInstances()
    {
        var client = await CreateClientAsync("items/espresso", "rich_text_cycle.json");

        var result = await client.GetItem("espresso").ExecuteAsync();

        Assert.True(result.IsSuccess);
        AssertRichTextCycle(result.Value.Item);
    }

    private static void AssertRichTextCycle(IContentItem espresso)
    {
        var ristretto = Assert.Single(ArticleOf(espresso).BodyCopy.GetEmbeddedContent());

        Assert.Equal("ristretto", ristretto.System.Codename);
        Assert.Same(espresso, Assert.Single(ArticleOf(ristretto).BodyCopy.GetEmbeddedContent()));
    }

    private static List<IEmbeddedContent> Related(IContentItem item) => [.. ArticleOf(item).RelatedArticles!];

    private static Article ArticleOf(IContentItem item) => Assert.IsAssignableFrom<IContentItem<Article>>(item).Elements;

    private static async Task<IDeliveryClient> CreateClientAsync(
        string path,
        string fixture,
        Action<IDeliveryClientBuilder>? configure = null) =>
        CreateClient(
            path,
            await File.ReadAllTextAsync(Path.Combine(Environment.CurrentDirectory, "Fixtures", "DeliveryClient", fixture)),
            configure);

    private static IDeliveryClient CreateClient(string path, string response, Action<IDeliveryClientBuilder>? configure = null)
    {
        var env = Guid.NewGuid().ToString();
        var mock = new MockHttpMessageHandler();
        mock.When($"https://deliver.kontent.ai/{env}/{path}").Respond("application/json", response);

        var services = new ServiceCollection();
        services.AddDistributedMemoryCache();
        services.AddSingleton<ITypeProvider, GeneratedTypeProvider>();
        services.AddDeliveryClient(
            new DeliveryOptions { EnvironmentId = env },
            d =>
            {
                d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mock);
                configure?.Invoke(d);
            });
        return services.BuildServiceProvider().GetRequiredService<IDeliveryClient>();
    }
}
