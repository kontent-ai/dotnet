using System.Text.Json;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.ContentItems;
using Kontent.Ai.Delivery.Generated;
using Kontent.Ai.Delivery.Tests.Models.ContentTypes;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.QueryBuilders;

/// <summary>
/// Dynamic queries resolve each item to its model at runtime when an <see cref="ITypeProvider"/> maps its type,
/// and leave it dynamic otherwise.
/// </summary>
public class RuntimeTypeResolutionTests
{
    private readonly Guid _guid = Guid.NewGuid();
    private readonly MockHttpMessageHandler _mockHttp = new();
    private string BaseUrl => $"https://deliver.kontent.ai/{_guid}";

    [Fact]
    public async Task GetItem_MappedType_IsTypedAndHydrated()
    {
        await RespondWithFixtureAsync("items/coffee_beverages_explained", "coffee_beverages_explained.json");

        var result = await CreateClient(new GeneratedTypeProvider(), "https://assets.example.com").GetItem("coffee_beverages_explained").ExecuteAsync();

        Assert.True(result.IsSuccess);
        var article = Assert.IsType<ContentItem<Article>>(result.Value.Item);
        Assert.Equal("coffee_beverages_explained", article.System.Codename);
        Assert.Equal("Coffee Beverages Explained", article.Elements.Title);
        Assert.NotNull(article.Elements.BodyCopy);
        Assert.NotEmpty(article.Elements.BodyCopy);
        var asset = article.Elements.TeaserImage!.First();
        Assert.StartsWith("https://assets.example.com/", asset.Url, StringComparison.Ordinal);
        Assert.NotNull(asset.Name);
        Assert.NotNull(article.Elements.Personas!.First().Codename);
        Assert.NotNull(article.Elements.PostDate?.Value);
    }

    [Fact]
    public async Task GetItem_WithoutTypeProvider_ReturnsDynamicElements()
    {
        await RespondWithFixtureAsync("items/coffee_beverages_explained", "coffee_beverages_explained.json");

        var result = await CreateClient().GetItem("coffee_beverages_explained").ExecuteAsync();

        Assert.True(result.IsSuccess);
        var item = Assert.IsAssignableFrom<IContentItem<IDynamicElements>>(result.Value.Item);
        Assert.Equal("coffee_beverages_explained", item.System.Codename);
        Assert.Equal("Coffee Beverages Explained", item.Elements["title"].GetProperty("value").GetString());
        Assert.Equal(["americano", "how_to_make_a_cappuccino"], result.Value.ModularContent.Keys.Order());

        var richText = await item.Elements["body_copy"].ParseRichTextAsync(result.Value.ModularContent);

        Assert.Equal(2, richText!.GetEmbeddedContent().Count());
    }

    [Fact]
    public async Task GetItems_WithTypeProvider_TypesMappedItemsAndLeavesTheRestDynamic()
    {
        await RespondWithFixtureAsync("items", "items.json");

        var result = await CreateClient(new GeneratedTypeProvider()).GetItems().ExecuteAsync();

        Assert.True(result.IsSuccess);
        var byType = result.Value.Items.ToLookup(i => i.System.Type);
        Assert.Equal(2, byType["article"].Count());
        Assert.All(byType["article"], item => Assert.IsType<ContentItem<Article>>(item));
        Assert.Equal(2, byType["office"].Count());
        Assert.All(byType["office"], item => Assert.IsType<ContentItem<Office>>(item));
        Assert.IsAssignableFrom<IContentItem<IDynamicElements>>(Assert.Single(byType["complete_content_type"]));
    }

    [Fact]
    public async Task GetItems_WithoutTypeProvider_AllItemsAreDynamic()
    {
        await RespondWithFixtureAsync("items", "items.json");

        var result = await CreateClient().GetItems().ExecuteAsync();

        Assert.True(result.IsSuccess);
        Assert.NotEmpty(result.Value.Items);
        Assert.All(result.Value.Items, item => Assert.IsAssignableFrom<IContentItem<IDynamicElements>>(item));
    }

    [Fact]
    public async Task GetItem_LinkedItemsAreStronglyTyped()
    {
        await RespondWithFixtureAsync("items/on_roasts", "on_roasts.json");

        var result = await CreateClient(new GeneratedTypeProvider()).GetItem("on_roasts").ExecuteAsync();

        Assert.True(result.IsSuccess);
        AssertRelatedArticles(result.Value.Item,
            ("coffee_processing_techniques", "Coffee processing techniques"),
            ("origins_of_arabica_bourbon", "Origins of Arabica Bourbon"));
    }

    [Fact]
    public async Task GetItems_LinkedItemsAreStronglyTyped()
    {
        await RespondWithFixtureAsync("items", "items.json");

        var result = await CreateClient(new GeneratedTypeProvider()).GetItems().ExecuteAsync();

        Assert.True(result.IsSuccess);
        AssertRelatedArticles(result.Value.Items.Single(i => i.System.Codename == "article_1"), ("article_2", "Title of article 2"));
    }

    [Fact]
    public async Task GetItems_StronglyTyped_LinkedItemsAreStronglyTyped()
    {
        await RespondWithFixtureAsync("items", "items.json");

        var result = await CreateClient(new GeneratedTypeProvider()).GetItems<Article>().ExecuteAsync();

        Assert.True(result.IsSuccess);
        AssertRelatedArticles(result.Value.Items.Single(i => i.System.Codename == "article_1"), ("article_2", "Title of article 2"));
    }

    // An application that returns a result from its own endpoint serializes the SDK's types as they are.
    [Fact]
    public async Task GetItems_SerializedByAnApplication_KeepsTheNamesOfTheApi()
    {
        await RespondWithFixtureAsync("items", "items.json");
        var result = await CreateClient().GetItems<IDynamicElements>().ExecuteAsync();

        var listing = JsonSerializer.SerializeToElement(result.Value, result.Value.GetType(), JsonSerializerOptions.Web);

        Assert.Equal(["items", "pagination", "modular_content", "hasNextPage"], listing.EnumerateObject().Select(p => p.Name));
        var item = listing.GetProperty("items")[0];
        Assert.Equal(["system", "elements"], item.EnumerateObject().Select(p => p.Name));
        Assert.Equal(JsonValueKind.String, item.GetProperty("system").GetProperty("last_modified").ValueKind);
    }

    [Fact]
    public async Task GetItemsFeed_StepAndWalk_TypeItemsAndTheirLinkedItems()
    {
        _mockHttp.When($"{BaseUrl}/items-feed").Respond("application/json", BuildFeedResponseWithLinkedItems());
        var query = CreateClient(new GeneratedTypeProvider()).GetItemsFeed();

        var page = await query.ExecuteAsync();
        var walked = await query.EnumerateAsync().ToListAsync();

        Assert.True(page.IsSuccess);
        AssertRelatedArticles(Assert.Single(page.Value.Items), ("linked_article", "Linked Article Title"));
        AssertRelatedArticles(Assert.Single(walked), ("linked_article", "Linked Article Title"));
    }

    [Fact]
    public async Task GetItems_WithAlreadyCancelledToken_SendsNothing()
    {
        var request = _mockHttp.When($"{BaseUrl}/items").Respond("application/json", "{}");
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CreateClient().GetItems().ExecuteAsync(cts.Token));

        Assert.Equal(0, _mockHttp.GetMatchCount(request));
    }

    [Fact]
    public async Task GetItems_CancelledWhileTheFirstItemIsTyped_TypesNoFurtherItem()
    {
        await RespondWithFixtureAsync("items", "items.json");
        using var cts = new CancellationTokenSource();
        var typeProvider = new CancellingTypeProvider(cts);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateClient(typeProvider).GetItems().ExecuteAsync(cts.Token));

        Assert.Single(typeProvider.RequestedTypes);
    }

    private IDeliveryClient CreateClient(ITypeProvider? typeProvider = null, string? customAssetDomain = null)
    {
        var services = new ServiceCollection();
        services.AddDeliveryClient(new DeliveryOptions { EnvironmentId = _guid.ToString(), CustomAssetDomain = customAssetDomain }, d => d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => _mockHttp));
        if (typeProvider is not null)
        {
            services.AddSingleton(typeProvider);
        }

        return services.BuildServiceProvider().GetRequiredService<IDeliveryClient>();
    }

    private async Task RespondWithFixtureAsync(string path, string fixture) =>
        _mockHttp.When($"{BaseUrl}/{path}").Respond("application/json", await LoadFixtureAsync(fixture));

    private static void AssertRelatedArticles(IContentItem item, params (string Codename, string Title)[] expected)
    {
        var article = Assert.IsAssignableFrom<IContentItem<Article>>(item);
        Assert.Equal(
            expected,
            article.Elements.RelatedArticles!
                .Select(linked => Assert.IsAssignableFrom<IEmbeddedContent<Article>>(linked))
                .Select(linked => (linked.System.Codename, linked.Elements.Title!))
                .OrderBy(linked => linked.Codename, StringComparer.Ordinal));
    }

    private sealed class CancellingTypeProvider(CancellationTokenSource cancellation) : ITypeProvider
    {
        public List<string> RequestedTypes { get; } = [];

        public Type? GetType(string contentType)
        {
            RequestedTypes.Add(contentType);
            cancellation.Cancel();
            return null;
        }

        public string? GetCodename(Type contentType) => null;
    }

    private static async Task<string> LoadFixtureAsync(string filename)
    {
        var path = Path.Combine(
            Environment.CurrentDirectory,
            $"Fixtures{Path.DirectorySeparatorChar}DeliveryClient{Path.DirectorySeparatorChar}{filename}");
        return await File.ReadAllTextAsync(path);
    }

    private static string BuildFeedResponseWithLinkedItems()
    {
        return $$"""
            {
              "items": [
                {
                  "system": {
                    "id": "{{Guid.NewGuid()}}",
                    "name": "Parent Article",
                    "codename": "parent_article",
                    "language": "en-US",
                    "type": "article",
                    "collection": "default",
                    "last_modified": "2024-01-01T00:00:00Z"
                  },
                  "elements": {
                    "title": {
                      "type": "text",
                      "name": "Title",
                      "value": "Parent Article Title"
                    },
                    "related_articles": {
                      "type": "modular_content",
                      "name": "Related articles",
                      "value": ["linked_article"]
                    }
                  }
                }
              ],
              "modular_content": {
                "linked_article": {
                  "system": {
                    "id": "{{Guid.NewGuid()}}",
                    "name": "Linked Article",
                    "codename": "linked_article",
                    "language": "en-US",
                    "type": "article",
                    "collection": "default",
                    "last_modified": "2024-01-01T00:00:00Z"
                  },
                  "elements": {
                    "title": {
                      "type": "text",
                      "name": "Title",
                      "value": "Linked Article Title"
                    },
                    "related_articles": {
                      "type": "modular_content",
                      "name": "Related articles",
                      "value": []
                    }
                  }
                }
              }
            }
            """;
    }
}
