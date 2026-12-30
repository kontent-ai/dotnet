using AwesomeAssertions;
using Kontent.Ai.Delivery.ContentItems;
using Kontent.Ai.Delivery.ContentItems.RichText;
using Kontent.Ai.Delivery.ContentItems.RichText.Blocks;

namespace Kontent.Ai.Delivery.Tests.RichText;

public class RichTextExtensionsTests
{
    [Fact]
    public void GetEmbeddedContentAndElements_TraverseNestedBlocks()
    {
        var richText = CreateNestedRichTextWithEmbedded(new RichTextTestModel { Title = "Nested item" });

        richText.GetEmbeddedContent<RichTextTestModel>().Should().ContainSingle()
            .Which.Elements.Title.Should().Be("Nested item");
        richText.GetEmbeddedElements<RichTextTestModel>().Should().ContainSingle()
            .Which.Title.Should().Be("Nested item");
    }

    [Fact]
    public void GetEmbeddedContentOfType_LooksOnlyAtTheGivenBlocks()
    {
        var richText = CreateNestedRichTextWithEmbedded(new RichTextTestModel { Title = "Nested item" });

        richText.GetEmbeddedContentOfType<RichTextTestModel>().Should().BeEmpty();
        ((HtmlNode)richText[0]).Children.GetEmbeddedContentOfType<RichTextTestModel>().Should().ContainSingle();
    }

    private static RichTextContent CreateNestedRichTextWithEmbedded(RichTextTestModel model)
    {
        var embedded = new ContentItem<RichTextTestModel>
        {
            System = new ContentItemSystemAttributes
            {
                Id = Guid.NewGuid(),
                Name = "Embedded item",
                Codename = "embedded_item",
                Type = "article",
                LastModified = DateTime.UtcNow,
                Language = "en-US",
                Collection = "default"
            },
            Elements = model
        };

        var rootBlock = new HtmlNode(
            TagName: "p",
            Attributes: new Dictionary<string, string>(),
            Children: [embedded]);

        return new RichTextContent([rootBlock]);
    }

    private sealed class RichTextTestModel
    {
        public required string Title { get; init; }
    }
}
