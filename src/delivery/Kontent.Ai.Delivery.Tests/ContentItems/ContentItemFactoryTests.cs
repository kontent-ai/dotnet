using System.Text.Json;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.ContentItems;
using Kontent.Ai.Delivery.Tests.Models.ContentTypes;

namespace Kontent.Ai.Delivery.Tests.ContentItems;

public class ContentItemFactoryTests
{
    private const string System = """
        "system": {
          "id": "cf106f4e-30a4-42ef-b313-b8ea3fd3e5c5", "name": "Test Article", "codename": "test_article", "language": "en-US", "type": "article",
          "collection": "default", "sitemap_locations": [], "last_modified": "2024-01-01T00:00:00Z", "workflow": "default", "workflow_step": "published"
        }
        """;

    private const string Item = $$"""{ {{System}}, "elements": { "title": { "type": "text", "name": "Title", "value": "Test Article Title" } } }""";

    [Fact]
    public void Create_Typed_ReadsSystemAndLeavesTheModelEmpty()
    {
        var item = ContentItemFactory.Create<Article>(JsonElement.Parse(Item));

        Assert.Equal(("test_article", "Test Article", "article"), (item.System.Codename, item.System.Name, item.System.Type));
        Assert.Null(item.Elements.Title);
    }

    [Fact]
    public void Create_Dynamic_KeepsTheElementsAsSent()
    {
        var item = ContentItemFactory.Create<IDynamicElements>(JsonElement.Parse(Item));

        Assert.Equal("Test Article Title", ((DynamicElements)item.Elements)["title"].GetProperty("value").GetString());
    }

    [Fact]
    public void Create_DynamicWithoutElements_IsEmpty()
    {
        var item = ContentItemFactory.Create<IDynamicElements>(JsonElement.Parse($$"""{ {{System}} }"""));

        Assert.Empty((DynamicElements)item.Elements);
    }

    [Theory]
    [InlineData(typeof(Article), typeof(ContentItem<Article>))]
    [InlineData(typeof(DynamicElements), typeof(ContentItem<DynamicElements>))]
    public void Create_ModelKnownAtRunTime_IsAnItemOfThatModel(Type modelType, Type itemType)
        => Assert.IsType(itemType, ContentItemFactory.Create(JsonElement.Parse(Item), modelType));

    [Fact]
    public void Create_WithoutSystem_SaysSo()
    {
        var exception = Assert.Throws<JsonException>(() => ContentItemFactory.Create<Article>(JsonElement.Parse("""{ "elements": {} }""")));

        Assert.Contains("system", exception.Message);
    }
}
