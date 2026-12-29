using System.Text.Json;
using AngleSharp.Html.Parser;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Configuration;
using Kontent.Ai.Delivery.ContentItems;
using Kontent.Ai.Delivery.ContentItems.Mapping;
using Kontent.Ai.Delivery.ContentItems.Processing;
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
        var deserializer = new ContentDeserializer(_jsonOptions);
        var htmlParser = new HtmlParser();
        var elementValueMapper = new ElementValueMapper(
            _jsonOptions,
            htmlParser,
            NullLogger<ElementValueMapper>.Instance);
        var linkedItemResolver = new LinkedItemResolver(typingStrategy, deserializer, NullLogger<LinkedItemResolver>.Instance);

        _mapper = new ContentItemMapper(
            typingStrategy,
            deserializer,
            elementValueMapper,
            linkedItemResolver);
    }

    [Fact]
    public async Task CompleteItems_MapsAssetElements()
    {
        var json = await LoadFixtureAsync("coffee_beverages_explained.json");
        var response = JsonSerializer.Deserialize<DeliveryItemResponse<Article>>(json, _jsonOptions)!;
        var item = response.Item;

        _mapper.CompleteItems([item], response.ModularContent);

        Assert.NotNull(item.Elements.TeaserImage);
        Assert.NotEmpty(item.Elements.TeaserImage);
        Assert.All(item.Elements.TeaserImage, asset => Assert.NotNull(asset.Url));
    }

    [Fact]
    public async Task CompleteItems_MapsTaxonomyElements()
    {
        var json = await LoadFixtureAsync("coffee_beverages_explained.json");
        var response = JsonSerializer.Deserialize<DeliveryItemResponse<Article>>(json, _jsonOptions)!;
        var item = response.Item;

        _mapper.CompleteItems([item], response.ModularContent);

        Assert.NotNull(item.Elements.Personas);
        Assert.NotEmpty(item.Elements.Personas);
        Assert.All(item.Elements.Personas, term =>
        {
            Assert.NotNull(term.Codename);
            Assert.NotNull(term.Name);
        });
    }

    [Fact]
    public async Task CompleteItems_MapsRichTextContent()
    {
        var json = await LoadFixtureAsync("coffee_beverages_explained.json");
        var response = JsonSerializer.Deserialize<DeliveryItemResponse<Article>>(json, _jsonOptions)!;
        var item = response.Item;

        _mapper.CompleteItems([item], response.ModularContent);

        Assert.NotNull(item.Elements.BodyCopy);
        Assert.NotEmpty(item.Elements.BodyCopy);
    }

    [Fact]
    public async Task CompleteItems_MapsLinkedItems()
    {
        // Use on_roasts.json which has actual related_articles values
        var json = await LoadFixtureAsync("on_roasts.json");
        var response = JsonSerializer.Deserialize<DeliveryItemResponse<Article>>(json, _jsonOptions)!;
        var item = response.Item;

        _mapper.CompleteItems([item], response.ModularContent);

        Assert.NotNull(item.Elements.RelatedArticles);
        Assert.NotEmpty(item.Elements.RelatedArticles);
        Assert.All(item.Elements.RelatedArticles, linked =>
        {
            Assert.NotNull(linked.System.Codename);
        });
    }

    [Fact]
    public async Task CompleteItems_HandlesRecursiveLinkedItems_WithoutStackOverflow()
    {
        var json = await LoadFixtureAsync("onroast_recursive_linked_items.json");
        var response = JsonSerializer.Deserialize<DeliveryItemResponse<Article>>(json, _jsonOptions)!;
        var item = response.Item;

        // Should not throw StackOverflowException
        _mapper.CompleteItems([item], response.ModularContent);

        Assert.NotNull(item.Elements.RelatedArticles);
        Assert.NotEmpty(item.Elements.RelatedArticles);
    }

    [Fact]
    public async Task CompleteItems_CircularReference_ReturnsSameRootInstance()
    {
        // Fixture has: on_roasts -> coffee_processing_techniques -> on_roasts (cycle)
        var json = await LoadFixtureAsync("onroast_recursive_linked_items.json");
        var response = JsonSerializer.Deserialize<DeliveryItemResponse<Article>>(json, _jsonOptions)!;
        var item = response.Item;

        _mapper.CompleteItems([item], response.ModularContent);

        Assert.NotNull(item.Elements.RelatedArticles);
        Assert.NotEmpty(item.Elements.RelatedArticles);

        // Find coffee_processing_techniques in related articles
        var coffeeProcessing = item.Elements.RelatedArticles
            .OfType<IContentItem<Article>>()
            .FirstOrDefault(a => a.System.Codename == "coffee_processing_techniques");

        Assert.NotNull(coffeeProcessing);
        Assert.NotNull(coffeeProcessing.Elements.RelatedArticles);

        // Find on_roasts in coffee_processing_techniques' related articles
        var circularOnRoasts = coffeeProcessing.Elements.RelatedArticles
            .OfType<IContentItem<Article>>()
            .FirstOrDefault(a => a.System.Codename == "on_roasts");

        Assert.NotNull(circularOnRoasts);

        // The circular reference should point to the SAME root instance
        Assert.Same(item, circularOnRoasts);
    }

    [Fact]
    public async Task CompleteItems_ItemFromAnotherConverter_FailsInsteadOfReturningAnEmptyModel()
    {
        var json = await LoadFixtureAsync("coffee_beverages_explained.json");
        var item = JsonSerializer.Deserialize<DeliveryItemResponse<Article>>(json, _jsonOptions)!.Item;

        var exception = Assert.Throws<InvalidOperationException>(
            () => _mapper.CompleteItems([item with { RawItemJson = null }], modularContent: null));

        Assert.Contains("coffee_beverages_explained", exception.Message);
    }

    [Fact]
    public async Task RuntimeTypeItems_CircularReference_ReturnsSameRootInstance()
    {
        // Same fixture and cycle as above, through the runtime-typed path: the root is deserialized from
        // its raw JSON after the type provider names the model, and must still be the instance the cycle
        // closes on.
        var json = await LoadFixtureAsync("onroast_recursive_linked_items.json");
        var response = JsonSerializer.Deserialize<DeliveryItemResponse<IDynamicElements>>(json, _jsonOptions)!;

        var runtimeItem = _mapper.RuntimeTypeItems([response.Item], response.ModularContent)[0];

        var item = Assert.IsAssignableFrom<IContentItem<Article>>(runtimeItem);
        var coffeeProcessing = item.Elements.RelatedArticles!
            .OfType<IContentItem<Article>>()
            .First(a => a.System.Codename == "coffee_processing_techniques");
        var circularOnRoasts = coffeeProcessing.Elements.RelatedArticles!
            .OfType<IContentItem<Article>>()
            .First(a => a.System.Codename == "on_roasts");

        Assert.Same(item, circularOnRoasts);
    }

    [Fact]
    public void RuntimeTypeItems_TypeWithoutAModel_KeepsWhatWasAlreadyRead()
    {
        const string json = """
            {
              "system": {
                "id": "f4b3fc05-e988-4dae-9ac1-a94aba566474", "name": "u", "codename": "u", "language": "default", "type": "type_without_a_model",
                "collection": "default", "sitemap_locations": [], "last_modified": "2026-12-01T10:00:00Z", "workflow": "default", "workflow_step": "published"
              },
              "elements": { "title": { "type": "text", "name": "Title", "value": "Untyped" } }
            }
            """;
        var read = JsonSerializer.Deserialize<ContentItem<IDynamicElements>>(json, _jsonOptions)!;

        var item = Assert.IsType<ContentItem<DynamicElements>>(Assert.Single(_mapper.RuntimeTypeItems([read], modularContent: null)));

        Assert.Same(read.System, item.System);
        Assert.Same(read.Elements, item.Elements);
    }

    [Fact]
    public async Task CompleteItems_HandlesRecursiveInlineLinkedItems_WithoutStackOverflow()
    {
        // This fixture has on_roasts with body_copy rich text containing an inline reference to itself
        var json = await LoadFixtureAsync("onroast_recursive_inline_linked_items.json");
        var response = JsonSerializer.Deserialize<DeliveryItemResponse<Article>>(json, _jsonOptions)!;
        var item = response.Item;

        // Should not throw StackOverflowException - cycle detection should break the recursion
        _mapper.CompleteItems([item], response.ModularContent);

        // Rich text content should be parsed despite self-reference
        Assert.NotNull(item.Elements.BodyCopy);
        Assert.NotEmpty(item.Elements.BodyCopy);

        // The embedded content item should be resolved (shallow due to cycle detection)
        var embeddedContent = item.Elements.BodyCopy.OfType<IEmbeddedContent>().FirstOrDefault();
        Assert.NotNull(embeddedContent);
        Assert.Equal("on_roasts", embeddedContent.System.Codename);
    }

    [Fact]
    public async Task Dependencies_ComeFromTheWire_NotFromMapping()
    {
        var json = await LoadFixtureAsync("coffee_beverages_explained.json");
        var response = JsonSerializer.Deserialize<DeliveryItemResponse<Article>>(json, _jsonOptions)!;

        // Nothing mapped: the keys are read from the raw item and its modular content alone.
        var dependencies = ResponseDependencyExtractor.Extract([response.Item], response.ModularContent);

        Assert.Contains(dependencies, d => d.StartsWith("item_"));
        Assert.Contains("taxonomy_personas", dependencies);
    }

    [Fact]
    public async Task CompleteItems_RespectsCancellation()
    {
        var json = await LoadFixtureAsync("coffee_beverages_explained.json");
        var response = JsonSerializer.Deserialize<DeliveryItemResponse<Article>>(json, _jsonOptions)!;
        var item = response.Item;

        var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            _mapper.CompleteItems([item], response.ModularContent, cancellationToken: cts.Token));
    }

    [Fact]
    public async Task CompleteItems_WithEmptyModularContent_GracefullyHandlesMissingLinkedItems()
    {
        // Arrange - simulates depth=0 where linked items are referenced but not in modular_content
        var json = await LoadFixtureAsync("coffee_beverages_explained.json");
        var response = JsonSerializer.Deserialize<DeliveryItemResponse<Article>>(json, _jsonOptions)!;
        var item = response.Item;

        // Act - should not throw
        _mapper.CompleteItems([item], new Dictionary<string, JsonElement>());

        // Assert - linked items list should be empty (not null, not throwing)
        Assert.NotNull(item.Elements.RelatedArticles);
        Assert.Empty(item.Elements.RelatedArticles);
    }

    [Fact]
    public async Task CompleteItems_WithNullModularContent_GracefullyHandlesMissingLinkedItems()
    {
        // Arrange - null modular_content
        var json = await LoadFixtureAsync("coffee_beverages_explained.json");
        var response = JsonSerializer.Deserialize<DeliveryItemResponse<Article>>(json, _jsonOptions)!;
        var item = response.Item;

        // Act - should not throw
        _mapper.CompleteItems([item], null);

        // Assert - linked items list should be empty (not null, not throwing)
        Assert.NotNull(item.Elements.RelatedArticles);
        Assert.Empty(item.Elements.RelatedArticles);
    }

    [Fact]
    public async Task CompleteItems_WithEmptyModularContent_GracefullyHandlesMissingEmbeddedContent()
    {
        // Arrange - fixture has embedded tweets in rich text, but modular_content is empty
        var json = await LoadFixtureAsync("coffee_beverages_explained.json");
        var response = JsonSerializer.Deserialize<DeliveryItemResponse<Article>>(json, _jsonOptions)!;
        var item = response.Item;

        // Act - should not throw
        _mapper.CompleteItems([item], new Dictionary<string, JsonElement>());

        // Assert - rich text should have blocks, but no embedded content (they're filtered out)
        Assert.NotNull(item.Elements.BodyCopy);
        var embeddedContent = item.Elements.BodyCopy.OfType<IEmbeddedContent>().ToList();
        Assert.Empty(embeddedContent); // Missing items are gracefully omitted
    }

    private static async Task<string> LoadFixtureAsync(string filename)
    {
        var path = Path.Combine(
            Environment.CurrentDirectory,
            $"Fixtures{Path.DirectorySeparatorChar}DeliveryClient{Path.DirectorySeparatorChar}{filename}");
        return await File.ReadAllTextAsync(path);
    }
}
