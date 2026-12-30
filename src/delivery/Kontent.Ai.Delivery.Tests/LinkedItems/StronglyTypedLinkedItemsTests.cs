using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Generated;
using Kontent.Ai.Delivery.Tests.Models.ContentTypes;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.LinkedItems;

public class StronglyTypedLinkedItemsTests
{
    private const string FixturesPath = "Fixtures/ContentLinkResolver";

    [Fact]
    public async Task LinkedItems_AreHydratedAsTheirModels_InOrder()
    {
        var client = await CreateDeliveryClientAsync("on_roasts.json");

        var response = await client.GetItem<Article>("on_roasts").ExecuteAsync();

        var articles = response.Value.Elements.RelatedArticles!.Select(Assert.IsAssignableFrom<IEmbeddedContent<Article>>).ToList();
        Assert.Equal(["coffee_processing_techniques", "origins_of_arabica_bourbon"], articles.Select(a => a.System.Codename));
        Assert.Equal(["Coffee processing techniques", "Origins of Arabica Bourbon"], articles.Select(a => a.Elements.Title));
        Assert.All(articles, a => Assert.Equal("article", a.System.Type));
        Assert.All(articles, a => Assert.NotNull(a.Elements.Summary));
        Assert.Equal(new Guid("117cdfae-52cf-4885-b271-66aef6825612"), articles[0].System.Id);
    }

    [Fact]
    public async Task LinkedItems_EmptyCollection_ReturnsEmpty()
    {
        // Arrange
        var client = await CreateDeliveryClientAsync("coffee_beverages_explained.json");

        // Act
        var response = await client.GetItem<Article>("coffee_beverages_explained").ExecuteAsync();

        // related_articles is empty in this fixture
        var relatedArticles = response.Value.Elements.RelatedArticles?.ToList();

        // Assert - should not throw, just be empty
        Assert.NotNull(relatedArticles);
        Assert.Empty(relatedArticles);
    }

    [Fact]
    public async Task LinkedItems_NestedInRichText_BothWorkCorrectly()
    {
        // Arrange
        var client = await CreateDeliveryClientAsync("coffee_beverages_explained.json");

        // Act
        var response = await client.GetItem<Article>("coffee_beverages_explained").ExecuteAsync();

        // Assert - both rich text embedded content and linked items should work
        Assert.NotNull(response.Value);

        // Rich text embedded content - coffee_beverages_explained has embedded items in body_copy
        var embeddedInRichText = response.Value.Elements.BodyCopy
            .OfType<IEmbeddedContent>()
            .ToList();

        Assert.NotEmpty(embeddedInRichText);
        Assert.Equal(2, embeddedInRichText.Count);

        // Verify embedded content types
        var codenames = embeddedInRichText.Select(e => e.System.Codename).ToList();
        Assert.Contains("americano", codenames);
        Assert.Contains("how_to_make_a_cappuccino", codenames);

        // Linked items - related_articles is empty for this article
        var linkedItems = response.Value.Elements.RelatedArticles!.ToList();
        Assert.Empty(linkedItems);
    }

    private async Task<IDeliveryClient> CreateDeliveryClientAsync(string fixtureFileName)
    {
        var mockHttp = new MockHttpMessageHandler();
        var guid = Guid.NewGuid().ToString();

        var codename = Path.GetFileNameWithoutExtension(fixtureFileName);
        var url = $"https://deliver.kontent.ai/{guid}/items/{codename}";

        var fixturePath = Path.Combine(Environment.CurrentDirectory, FixturesPath, fixtureFileName);
        mockHttp.When(url).Respond("application/json", await File.ReadAllTextAsync(fixturePath));

        var services = new ServiceCollection();
        services.AddDeliveryClient(new DeliveryOptions { EnvironmentId = guid }, d => d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mockHttp));

        services.AddSingleton<ITypeProvider, GeneratedTypeProvider>();

        var provider = services.BuildServiceProvider();
        return (DeliveryClient)provider.GetRequiredService<IDeliveryClient>();
    }
}
