using AngleSharp.Html.Parser;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.ContentItems.Elements;
using Kontent.Ai.Delivery.ContentItems.Processing;
using Kontent.Ai.Delivery.ContentItems.RichText.Blocks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kontent.Ai.Delivery.Tests.ContentItems.Processing;

public class RichTextParserTests
{
    [Fact]
    public void Convert_EmbeddedObjectWithoutCodename_ThrowsInvalidOperationException()
    {
        var parser = new RichTextParser(new HtmlParser(), NullLogger.Instance);
        var element = CreateElement("<object type=\"application/kenticocloud\"></object>");

        var exception = Assert.Throws<InvalidOperationException>(() =>
            parser.Convert(
                element,
                _ => null));

        Assert.Contains("data-codename", exception.Message);
    }

    [Fact]
    public void Convert_FigureWithoutImageElement_IsIgnored()
    {
        var parser = new RichTextParser(new HtmlParser(), NullLogger.Instance);
        var element = CreateElement("<figure><span>No image tag</span></figure>");

        var result = parser.Convert(
            element,
            _ => null);

        Assert.NotNull(result);
        Assert.Empty(result.GetInlineImages());
    }

    [Fact]
    public void Convert_FigureWithInvalidAssetId_IsIgnored()
    {
        var parser = new RichTextParser(new HtmlParser(), NullLogger.Instance);
        var element = CreateElement("<figure><img data-asset-id=\"not-a-guid\" /></figure>");

        var result = parser.Convert(
            element,
            _ => null);

        Assert.NotNull(result);
        Assert.Empty(result.GetInlineImages());
    }

    [Fact]
    public async Task Convert_AnchorWithInvalidDataItemId_IsRenderedAsRegularAnchor()
    {
        // An <a data-item-id="..."> where the value is not a valid GUID is not recognised
        // as a content item link. It falls through to ParseHtmlElement and becomes a
        // plain HtmlNode, preserving all attributes including the malformed data-item-id.
        var parser = new RichTextParser(new HtmlParser(), NullLogger.Instance);
        var element = CreateElement(
            "<p><a data-item-id=\"not-a-guid\" href=\"/path\">click here</a></p>");

        var result = parser.Convert(
            element,
            _ => null);

        Assert.NotNull(result);
        Assert.Empty(result.GetContentItemLinks());

        var html = await result.ToHtmlAsync();
        Assert.Contains("click here", html);
        Assert.Contains("href=\"/path\"", html);
        Assert.Contains("data-item-id=\"not-a-guid\"", html);
    }

    [Fact]
    public void Convert_FigureWithUnknownAssetId_IsIgnored()
    {
        var parser = new RichTextParser(new HtmlParser(), NullLogger.Instance);
        var missingAssetId = Guid.NewGuid();
        var element = CreateElement($"<figure><img data-asset-id=\"{missingAssetId}\" /></figure>");

        var result = parser.Convert(
            element,
            _ => null);

        Assert.NotNull(result);
        Assert.Empty(result.GetInlineImages());
    }

    private static RichTextElementData CreateElement(string value) =>
        new("body", value, new Dictionary<Guid, InlineImage>(), new Dictionary<Guid, IContentLink>());
}
