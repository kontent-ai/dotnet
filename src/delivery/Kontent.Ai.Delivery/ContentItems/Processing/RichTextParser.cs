using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Kontent.Ai.Delivery.ContentItems.RichText;
using Kontent.Ai.Delivery.ContentItems.RichText.Blocks;
using Kontent.Ai.Delivery.Logging;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.ContentItems.Processing;

internal sealed class RichTextParser(
    IHtmlParser parser,
    ILogger? logger = null)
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
        IRichTextElementValue element,
        Func<string, object?> getLinkedItem,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var document = parser.ParseDocument(element.Value);

        if (document.Body is null)
        {
            if (logger is not null)
            {
                LoggerMessages.RichTextParsingFailed(logger, element.Codename);
            }
            throw new InvalidOperationException("Failed to parse rich text HTML: document body is null.");
        }

        List<IRichTextBlock> blocks = [];
        foreach (var childNode in document.Body.ChildNodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var block = ParseNode(childNode, element, getLinkedItem, currentDepth: 0, cancellationToken);
            if (block is not null)
                blocks.Add(block);
        }

        return new RichTextContent(blocks);
    }

    private IRichTextBlock? ParseNode(
        INode node,
        IRichTextElementValue element,
        Func<string, object?> getLinkedItem,
        int currentDepth,
        CancellationToken cancellationToken)
    {
        // Guard against excessive recursion depth to prevent stack overflow
        if (currentDepth > MaxParsingDepth)
        {
            if (logger is not null)
            {
                LoggerMessages.RichTextMaxDepthExceeded(logger, MaxParsingDepth);
            }
            return null;
        }

        return node switch
        {
            // Parse special Kontent.ai elements
            IElement { TagName: "OBJECT" } el
                => ParseEmbeddedContent(el, getLinkedItem),

            IElement { TagName: "FIGURE" } el when TryGetInlineImage(el, element, out var image)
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
            if (logger is not null)
            {
                LoggerMessages.EmbeddedContentMissingCodename(logger);
            }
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
            if (logger is not null)
            {
                LoggerMessages.EmbeddedContentNotFound(logger, codename);
            }
            return null;
        }

        return embeddedContent;
    }

    private ContentItemLink ParseContentItemLink(
        IElement anchorElement,
        Guid itemId,
        IRichTextElementValue elementValue,
        Func<string, object?> getLinkedItem,
        int currentDepth,
        CancellationToken cancellationToken)
    {
        var metadata = elementValue.Links?.TryGetValue(itemId, out var link) == true ? link : null;

        List<IRichTextBlock> children = [];
        foreach (var childNode in anchorElement.ChildNodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var childBlock = ParseNode(childNode, elementValue, getLinkedItem, currentDepth + 1, cancellationToken);
            if (childBlock is not null)
                children.Add(childBlock);
        }

        // Extract other attributes (excluding data-item-id)
        var attributes = anchorElement.Attributes
            .Where(a => a.Name != "data-item-id")
            .ToDictionary(a => a.Name, a => a.Value);

        return new ContentItemLink(itemId, metadata, children, attributes);
    }

    private HtmlNode ParseHtmlElement(
        IElement element,
        IRichTextElementValue elementValue,
        Func<string, object?> getLinkedItem,
        int currentDepth,
        CancellationToken cancellationToken)
    {
        List<IRichTextBlock> children = [];
        foreach (var childNode in element.ChildNodes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var childBlock = ParseNode(childNode, elementValue, getLinkedItem, currentDepth + 1, cancellationToken);
            if (childBlock is not null)
                children.Add(childBlock);
        }

        var attributes = element.Attributes.ToDictionary(a => a.Name, a => a.Value);

        return new HtmlNode(element.TagName.ToLowerInvariant(), attributes, children);
    }

    private bool TryGetItemId(IElement element, out Guid itemId)
    {
        var dataItemId = element.GetAttribute("data-item-id");
        if (Guid.TryParse(dataItemId, out itemId))
        {
            return true;
        }

        if (!string.IsNullOrEmpty(dataItemId) && logger is not null)
        {
            LoggerMessages.RichTextLinkIdParsingFailed(logger, dataItemId);
        }
        return false;
    }

    private bool TryGetInlineImage(
        IElement figureBlock,
        IRichTextElementValue element,
        out IInlineImage image)
    {
        var img = figureBlock.Children
            .FirstOrDefault(child => child.TagName?.Equals("img", StringComparison.OrdinalIgnoreCase) == true);

        if (img is null)
        {
            image = null!;
            return false;
        }

        var dataAssetId = img.GetAttribute("data-asset-id");
        if (!Guid.TryParse(dataAssetId, out var assetId))
        {
            image = null!;
            return false;
        }

        if (element.Images?.TryGetValue(assetId, out var inlineImage) == true)
        {
            image = inlineImage;
            return true;
        }

        if (logger is not null)
        {
            LoggerMessages.InlineImageNotFound(logger, assetId);
        }
        image = null!;
        return false;
    }
}
