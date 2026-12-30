using System.Text.Json;
using AngleSharp.Html.Parser;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Configuration;
using Kontent.Ai.Delivery.ContentItems;
using Kontent.Ai.Delivery.ContentItems.Mapping;
using Kontent.Ai.Delivery.Generated;
using Kontent.Ai.Delivery.Tests.Models.ContentTypes;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kontent.Ai.Delivery.Tests.ContentItems.Mapping;

public sealed class ContentItemMapperTests
{
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly ContentItemMapper _mapper;

    public ContentItemMapperTests()
    {
        _jsonOptions = RefitSettingsProvider.CreateDefaultJsonSerializerOptions();

        var typeProvider = new GeneratedTypeProvider();
        var typingStrategy = new ItemTypingStrategy(typeProvider, NullLogger<ItemTypingStrategy>.Instance);
        var htmlParser = new HtmlParser();
        var elementValueMapper = new ElementValueMapper(
            _jsonOptions,
            htmlParser,
            NullLogger<ElementValueMapper>.Instance);
        var linkedItemResolver = new LinkedItemResolver(typingStrategy, NullLogger<LinkedItemResolver>.Instance);

        _mapper = new ContentItemMapper(
            typingStrategy,
            elementValueMapper,
            linkedItemResolver);
    }

    [Fact]
    public void MapRuntimeTyped_TypeWithoutAModel_StaysDynamic()
    {
        var json = JsonElement.Parse("""
            {
              "system": {
                "id": "f4b3fc05-e988-4dae-9ac1-a94aba566474", "name": "u", "codename": "u", "language": "default", "type": "type_without_a_model",
                "collection": "default", "sitemap_locations": [], "last_modified": "2026-12-01T10:00:00Z", "workflow": "default", "workflow_step": "published"
              },
              "elements": { "title": { "type": "text", "name": "Title", "value": "Untyped" } }
            }
            """);

        var item = Assert.IsType<ContentItem<DynamicElements>>(Assert.Single(_mapper.MapRuntimeTyped(Raw(json))));

        Assert.Equal("Untyped", item.Elements["title"].GetProperty("value").GetString());
    }

    [Fact]
    public async Task Map_RespectsCancellation()
    {
        var raw = await LoadFixtureAsync("coffee_beverages_explained.json");

        var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            _mapper.Map<Article>(raw, cancellationToken: cts.Token));
    }

    [Fact]
    public async Task Map_WithEmptyModularContent_GracefullyHandlesMissingEmbeddedContent()
    {
        // Arrange - fixture has embedded tweets in rich text, but modular_content is empty
        var raw = await LoadFixtureAsync("coffee_beverages_explained.json");

        // Act - should not throw
        var item = _mapper.Map<Article>(raw with { ModularContent = new Dictionary<string, JsonElement>() })[0];

        // Assert - rich text should have blocks, but no embedded content (they're filtered out)
        Assert.NotNull(item.Elements.BodyCopy);
        var embeddedContent = item.Elements.BodyCopy.OfType<IEmbeddedContent>().ToList();
        Assert.Empty(embeddedContent); // Missing items are gracefully omitted
    }

    [Fact]
    public async Task Map_ItemEmbeddingItself_ClosesOnTheRoot()
    {
        var raw = await LoadFixtureAsync("onroast_recursive_inline_linked_items.json");

        var item = _mapper.Map<Article>(raw)[0];

        Assert.Same(item, item.Elements.BodyCopy.OfType<IEmbeddedContent>().First());
    }

    // Mapping one linked item inside another would overflow this stack long before the end of the chain,
    // which ends the test process instead of failing the test.
    [Fact]
    public void Map_LongChainOfLinkedItems_FitsASmallStack()
    {
        const int length = 3_000;
        var modularContent = Enumerable.Range(1, length - 1).ToDictionary(i => $"item_{i}", i => ChainedArticle(i, isLast: i == length - 1));
        var raw = new RawItems { Items = [ChainedArticle(0, isLast: false)], ModularContent = modularContent };

        IContentItem<Article>? root = null;
        Exception? failure = null;
        var thread = new Thread(() => failure = Record.Exception(() => root = _mapper.Map<Article>(raw)[0]), maxStackSize: 512 * 1024);
        thread.Start();
        thread.Join();

        Assert.Null(failure);
        IContentItem<Article> last = root!;
        for (var i = 1; i < length; i++)
        {
            last = Assert.IsAssignableFrom<IContentItem<Article>>(Assert.Single(last.Elements.RelatedArticles!));
            Assert.Equal($"item_{i}", last.System.Codename);
        }

        Assert.Empty(last.Elements.RelatedArticles!);
    }

    private static JsonElement ChainedArticle(int index, bool isLast) => JsonSerializer.Deserialize<JsonElement>(
        $$"""
        {
          "system": {
            "id": "f4b3fc05-e988-4dae-9ac1-a94aba566474", "name": "item_{{index}}", "codename": "item_{{index}}", "language": "default", "type": "article",
            "collection": "default", "sitemap_locations": [], "last_modified": "2026-12-01T10:00:00Z", "workflow": "default", "workflow_step": "published"
          },
          "elements": {
            "related_articles": { "type": "modular_content", "name": "Related articles", "value": [{{(isLast ? "" : $"\"item_{index + 1}\"")}}] }
          }
        }
        """);

    private static RawItems Raw(JsonElement item) => new() { Items = [item], ModularContent = new Dictionary<string, JsonElement>() };

    private static async Task<RawItems> LoadFixtureAsync(string filename)
    {
        var path = Path.Combine(
            Environment.CurrentDirectory,
            $"Fixtures{Path.DirectorySeparatorChar}DeliveryClient{Path.DirectorySeparatorChar}{filename}");
        var response = JsonSerializer.Deserialize<RawItem>(await File.ReadAllTextAsync(path))!;
        return new RawItems { Items = [response.Item], ModularContent = response.ModularContent };
    }
}
