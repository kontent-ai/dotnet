using Kontent.Ai.Delivery.ContentItems.RichText;
using Kontent.Ai.Delivery.ContentItems.RichText.Blocks;

namespace Kontent.Ai.Delivery.Tests.RichText;

public class RichTextContentTests
{
    [Fact]
    public async Task Empty_IsParagraphWithLineBreak()
    {
        var sut = RichTextContent.Empty;

        Assert.Single(sut);
        Assert.Equal("<p><br></p>", await sut.ToHtmlAsync());
    }

    [Fact]
    public void CountAndIndexer_ExposeTheBlocks()
    {
        var first = new TextNode("first");
        var second = new TextNode("second");
        var sut = new RichTextContent([first, second]);

        Assert.Equal(2, sut.Count);
        Assert.Same(second, sut[1]);
    }
}
