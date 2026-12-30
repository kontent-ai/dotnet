using System.Text.Json;
using Kontent.Ai.Delivery.ContentItems.Elements;

namespace Kontent.Ai.Delivery.Tests.ContentItems.Mapping;

public sealed class RichTextElementEnvelopeReaderTests
{
    [Fact]
    public void RichTextElementEnvelopeReader_ParsesImagesAndLinks()
    {
        using var doc = JsonDocument.Parse(
            """
            {
              "value": "<p>Hello world</p>",
              "images": {
                "11111111-1111-1111-1111-111111111111": {
                  "description": "Hero",
                  "url": "https://example.com/image.jpg",
                  "height": 100,
                  "width": 200,
                  "image_id": "11111111-1111-1111-1111-111111111111"
                }
              },
              "links": {
                "22222222-2222-2222-2222-222222222222": {
                  "codename": "linked_item",
                  "url_slug": "linked-item",
                  "type": "article"
                }
              }
            }
            """);

        var richText = RichTextElementEnvelopeReader.Read(doc.RootElement);

        Assert.Equal("<p>Hello world</p>", richText.Value);

        Assert.Single(richText.Images);
        var image = richText.Images.Values.Single();
        Assert.Equal("https://example.com/image.jpg", image.Url);
        Assert.Equal("Hero", image.Description);
        Assert.Equal(100, image.Height);
        Assert.Equal(200, image.Width);
        Assert.Equal(Guid.Parse("11111111-1111-1111-1111-111111111111"), image.ImageId);

        Assert.Single(richText.Links);
    }

    [Fact]
    public void RichTextElementEnvelopeReader_MatchesPropertyNamesCaseInsensitively()
    {
        using var doc = JsonDocument.Parse(
            """
            {
              "type": "rich_text",
              "name": "Body Copy",
              "value": "<p>Hello world</p>",
              "images": {
                "11111111-1111-1111-1111-111111111111": {
                  "Description": "Hero",
                  "URL": "https://example.com/image.jpg",
                  "Image_Id": "11111111-1111-1111-1111-111111111111"
                }
              },
              "links": {
                "22222222-2222-2222-2222-222222222222": {
                  "Codename": "linked_item",
                  "Url_Slug": "linked-item",
                  "Type": "article"
                }
              }
            }
            """);

        var richText = RichTextElementEnvelopeReader.Read(doc.RootElement);

        var image = richText.Images.Values.Single();
        Assert.Equal("https://example.com/image.jpg", image.Url);
        Assert.Equal("Hero", image.Description);

        var link = richText.Links.Values.Single();
        Assert.Equal("linked_item", link.Codename);
        Assert.Equal("article", link.ContentTypeCodename);
    }
}
