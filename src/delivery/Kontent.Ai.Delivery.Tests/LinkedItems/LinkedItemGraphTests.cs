using Kontent.Ai.Delivery.Abstractions;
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

    // Memoization is per root, not per response. A change to that decision flips Assert.NotSame here and in
    // the dynamic twin below.
    [Fact]
    public async Task GetItems_Typed_LinkedItemSharedByTwoRoots_IsOneInstancePerRoot()
    {
        var client = await CreateClientAsync("items", "articles_sharing_a_linked_item.json");

        var result = await client.GetItems<Article>().ExecuteAsync();

        Assert.True(result.IsSuccess);
        var (first, second) = SharedLinkedItem(result.Value.Items);
        Assert.NotSame(first, second);
    }

    [Fact]
    public async Task GetItems_Dynamic_LinkedItemSharedByTwoRoots_IsOneInstancePerRoot()
    {
        var client = await CreateClientAsync("items", "articles_sharing_a_linked_item.json");

        var result = await client.GetItems().ExecuteAsync();

        Assert.True(result.IsSuccess);
        var (first, second) = SharedLinkedItem(result.Value.Items);
        Assert.NotSame(first, second);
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

    private static async Task<IDeliveryClient> CreateClientAsync(string path, string fixture)
    {
        var env = Guid.NewGuid().ToString();
        var mock = new MockHttpMessageHandler();
        mock.When($"https://deliver.kontent.ai/{env}/{path}")
            .Respond("application/json", await File.ReadAllTextAsync(
                Path.Combine(Environment.CurrentDirectory, "Fixtures", "DeliveryClient", fixture)));

        var services = new ServiceCollection();
        services.AddSingleton<ITypeProvider, GeneratedTypeProvider>();
        services.AddDeliveryClient(
            new DeliveryOptions { EnvironmentId = env },
            d => d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mock));
        return services.BuildServiceProvider().GetRequiredService<IDeliveryClient>();
    }
}
