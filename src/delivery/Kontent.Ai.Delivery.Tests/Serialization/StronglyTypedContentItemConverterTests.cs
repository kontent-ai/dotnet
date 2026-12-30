using System.Text.Json;
using Kontent.Ai.Delivery.ContentItems;
using Kontent.Ai.Delivery.Serialization.Converters;
using Kontent.Ai.Delivery.Tests.Models.ContentTypes;

namespace Kontent.Ai.Delivery.Tests.Serialization;

/// <summary>
/// The converter reads the system attributes and keeps the raw JSON. ContentItemMapper fills the model from it later.
/// </summary>
public class StronglyTypedContentItemConverterTests
{
    private static readonly JsonSerializerOptions Options = new() { Converters = { new ContentItemConverterFactory() } };

    [Fact]
    public void Read_KeepsTheRawJsonAndLeavesTheModelEmpty()
    {
        var item = JsonSerializer.Deserialize<ContentItem<Article>>("""
            {
              "system": {
                "id": "cf106f4e-30a4-42ef-b313-b8ea3fd3e5c5", "name": "Test Article", "codename": "test_article", "language": "en-US", "type": "article",
                "collection": "default", "sitemap_locations": [], "last_modified": "2024-01-01T00:00:00Z", "workflow": "default", "workflow_step": "published"
              },
              "elements": { "title": { "type": "text", "name": "Title", "value": "Test Article Title" } }
            }
            """, Options)!;

        Assert.Equal(("test_article", "Test Article", "article"), (item.System.Codename, item.System.Name, item.System.Type));
        Assert.Null(item.Elements.Title);
        var rawTitle = item.RawItemJson!.Value.GetProperty("elements").GetProperty("title");
        Assert.Equal("Test Article Title", rawTitle.GetProperty("value").GetString());
    }

    [Fact]
    public void Read_MissingSystemProperty_ThrowsJsonException()
    {
        var exception = Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<ContentItem<Article>>("""{ "elements": {} }""", Options));

        Assert.Contains("system", exception.Message);
    }
}
