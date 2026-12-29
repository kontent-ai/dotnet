using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Kontent.Ai.Delivery.ContentItems.Elements;
using Kontent.Ai.Delivery.ContentItems.RichText;
using Kontent.Ai.Delivery.ContentItems.RichText.Blocks;
using Kontent.Ai.Delivery.Logging;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.ContentItems.Processing;

internal sealed class RichTextParser(
    IHtmlParser parser,
    ILogger logger)
{
    /// <summary>
    /// Maximum depth for recursive rich text parsing to prevent stack overflow on deeply nested content.
    /// The value is the SDK's own choice: the Delivery API has no documented limit on HTML nesting.
    /// </summary>
    private const int MaxParsingDepth = 100;

    /// <summary>
    /// Converts a rich text element to structured content.
    /// </summary>
    internal IRichTextContent Convert(
        RichTextElementData element,
        Func<string, object?> getLinkedItem,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var document = parser.ParseDocument(element.Value);

        if (document.Body is null)
        {
            LoggerMessages.RichTextParsingFailed(logger, element.Codename);
            throw new InvalidOperationException("Failed to parse rich text HTML: document body is null.");
        }

        return new RichTextContent(ParseChildren(document.Body, element, getLinkedItem, depth: 0, cancellationToken));
    }

    private List<IRichTextBlock> ParseChildren(
        INode parent,
        RichTextElementData element,
        Func<string, object?> getLinkedItem,
        int depth,
        CancellationToken cancellationToken)
    {
        List<IRichTextBlock> blocks = [];
        foreach (var childNode in parent.ChildNodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (ParseNode(childNode, element, getLinkedItem, depth, cancellationToken) is { } block)
                blocks.Add(block);
        }

        return blocks;
    }

    private IRichTextBlock? ParseNode(
        INode node,
        RichTextElementData element,
        Func<string, object?> getLinkedItem,
        int currentDepth,
        CancellationToken cancellationToken)
    {
        // Guard against excessive recursion depth to prevent stack overflow
        if (currentDepth > MaxParsingDepth)
        {
            LoggerMessages.RichTextMaxDepthExceeded(logger, MaxParsingDepth);
            return null;
        }

        return node switch
        {
            // Parse special Kontent.ai elements
            IElement { TagName: "OBJECT" } el
                => ParseEmbeddedContent(el, getLinkedItem),

            IElement { TagName: "FIGURE" } el when FindInlineImage(el, element) is { } image
                => image,

            IElement { TagName: "A" } el when TryGetItemId(el, out var itemId)
                => ParseContentItemLink(el, itemId, element, getLinkedItem, currentDepth, cancellationToken),

            // Parse all HTML elements into structured tree
            IElement el
                => ParseHtmlElement(el, element, getLinkedItem, currentDepth, cancellationToken),

            // Text nodes become TextNode leaf blocks.
            IText text when !string.IsNullOrEmpty(text.TextContent)
                => new TextNode(text.TextContent),

            _ => null
        };
    }

    private IRichTextBlock? ParseEmbeddedContent(IElement element, Func<string, object?> getLinkedItem)
    {
        var codename = element.GetAttribute("data-codename");
        if (string.IsNullOrEmpty(codename))
        {
            LoggerMessages.EmbeddedContentMissingCodename(logger);
            throw new InvalidOperationException(
                "Embedded item/component is missing required 'data-codename' attribute. " +
                $"Element HTML: {element.OuterHtml}");
        }

        var contentItem = getLinkedItem(codename);

        // ContentItem<T> implements IEmbeddedContent<T>, so we can cast directly
        // If content item couldn't be resolved (depth limit, etc.), return null
        // Null blocks are filtered out by the caller
        if (contentItem is not IEmbeddedContent embeddedContent)
        {
            LoggerMessages.EmbeddedContentNotFound(logger, codename);
            return null;
        }

        return embeddedContent;
    }

    private ContentItemLink ParseContentItemLink(
        IElement anchorElement,
        Guid itemId,
        RichTextElementData element,
        Func<string, object?> getLinkedItem,
        int currentDepth,
        CancellationToken cancellationToken)
    {
        var children = ParseChildren(anchorElement, element, getLinkedItem, currentDepth + 1, cancellationToken);

        // Extract other attributes (excluding data-item-id)
        var attributes = anchorElement.Attributes
            .Where(a => a.Name != "data-item-id")
            .ToDictionary(a => a.Name, a => a.Value);

        return new ContentItemLink(itemId, element.Links.GetValueOrDefault(itemId), children, attributes);
    }

    private HtmlNode ParseHtmlElement(
        IElement htmlElement,
        RichTextElementData element,
        Func<string, object?> getLinkedItem,
        int currentDepth,
        CancellationToken cancellationToken)
    {
        var children = ParseChildren(htmlElement, element, getLinkedItem, currentDepth + 1, cancellationToken);
        var attributes = htmlElement.Attributes.ToDictionary(a => a.Name, a => a.Value);

        return new HtmlNode(htmlElement.TagName.ToLowerInvariant(), attributes, children);
    }

    private bool TryGetItemId(IElement element, out Guid itemId)
    {
        var dataItemId = element.GetAttribute("data-item-id");
        if (Guid.TryParse(dataItemId, out itemId))
        {
            return true;
        }

        if (!string.IsNullOrEmpty(dataItemId))
        {
            LoggerMessages.RichTextLinkIdParsingFailed(logger, dataItemId);
        }
        return false;
    }

    private InlineImage? FindInlineImage(IElement figure, RichTextElementData element)
    {
        var img = figure.Children.FirstOrDefault(child => child.TagName == "IMG");
        if (!Guid.TryParse(img?.GetAttribute("data-asset-id"), out var assetId))
        {
            return null;
        }

        if (!element.Images.TryGetValue(assetId, out var image))
        {
            LoggerMessages.InlineImageNotFound(logger, assetId);
        }

        return image;
    }
}
