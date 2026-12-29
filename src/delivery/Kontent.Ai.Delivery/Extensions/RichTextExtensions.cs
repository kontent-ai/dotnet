using System.Text.Json;
using Kontent.Ai.Delivery.Configuration;
using Kontent.Ai.Delivery.ContentItems;
using Kontent.Ai.Delivery.ContentItems.Elements;
using Kontent.Ai.Delivery.ContentItems.Processing;
using Kontent.Ai.Delivery.ContentItems.RichText.Resolution;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kontent.Ai.Delivery;

/// <summary>
/// Extension methods for working with rich text content.
/// </summary>
public static class RichTextExtensions
{
    // Shared by concurrent callers. AngleSharp's maintainer calls HtmlParser reusable but not thread-safe
    // (AngleSharp issue 1151); a stress test of 1.4 million concurrent parses on shared parsers found no
    // wrong tree and no exception.
    private static readonly Lazy<RichTextParser> DefaultRichTextParser = new(
        () => new RichTextParser(new AngleSharp.Html.Parser.HtmlParser(), NullLogger.Instance),
        LazyThreadSafetyMode.ExecutionAndPublication);

    private static readonly Lazy<JsonSerializerOptions> ContentItemDeserializerOptions = new(
        RefitSettingsProvider.CreateDefaultJsonSerializerOptions,
        LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>
    /// Converts structured rich text content to an HTML string.
    /// </summary>
    /// <param name="richText">The structured rich text content.</param>
    /// <param name="resolver">Optional HTML resolver. If null, uses default resolvers.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The HTML representation of the rich text content.</returns>
    public static ValueTask<string> ToHtmlAsync(
        this IRichTextContent richText,
        IHtmlResolver? resolver = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(richText);

        resolver ??= new HtmlResolverBuilder().Build();

        return resolver.ResolveAsync(richText, cancellationToken);
    }

    /// <summary>
    /// Retrieves all blocks of a specific type from rich text content, including nested blocks.
    /// Uses recursive traversal to find blocks within content item links.
    /// </summary>
    /// <typeparam name="TBlock">The type of block to retrieve.</typeparam>
    /// <param name="richText">The rich text content to search.</param>
    /// <returns>An enumerable of all blocks of the specified type.</returns>
    public static IEnumerable<TBlock> GetBlocks<TBlock>(this IRichTextContent richText)
        where TBlock : IRichTextBlock
    {
        ArgumentNullException.ThrowIfNull(richText);

        return richText.SelectMany(GetBlocksRecursive<TBlock>);
    }

    /// <summary>
    /// Recursively traverses a block and its children to find all blocks of a specific type.
    /// </summary>
    private static IEnumerable<TBlock> GetBlocksRecursive<TBlock>(IRichTextBlock block)
        where TBlock : IRichTextBlock
    {
        if (block is TBlock typedBlock)
            yield return typedBlock;

        if (block is IBlockWithChildren blockWithChildren)
        {
            foreach (var child in blockWithChildren.Children.SelectMany(GetBlocksRecursive<TBlock>))
                yield return child;
        }
    }

    /// <summary>
    /// Gets all content item links from rich text content, including nested links.
    /// </summary>
    /// <param name="richText">The rich text content to search.</param>
    /// <returns>An enumerable of all content item links.</returns>
    public static IEnumerable<IContentItemLink> GetContentItemLinks(this IRichTextContent richText) => richText.GetBlocks<IContentItemLink>();

    /// <summary>
    /// Gets all embedded content (components and linked items) from the rich text content.
    /// </summary>
    /// <param name="richText">The rich text content to search.</param>
    /// <returns>An enumerable of all embedded content blocks.</returns>
    public static IEnumerable<IEmbeddedContent> GetEmbeddedContent(this IRichTextContent richText) => richText.GetBlocks<IEmbeddedContent>();

    /// <summary>
    /// Gets the strongly-typed embedded content of a specific model type from rich text content,
    /// <b>including blocks nested inside links, tables and other elements</b>.
    /// </summary>
    /// <remarks>
    /// Searches the whole tree. To filter one sequence of blocks without descending into it, use
    /// <see cref="GetEmbeddedContentOfType{TModel}"/>.
    /// </remarks>
    /// <typeparam name="TModel">The model type to filter by.</typeparam>
    /// <param name="richText">The rich text content to search.</param>
    /// <returns>A sequence of strongly-typed embedded content matching the specified model type.</returns>
    /// <example>
    /// <code>
    /// // Get all embedded articles from rich text
    /// var articles = richText.GetEmbeddedContent&lt;Article&gt;();
    /// foreach (var article in articles)
    /// {
    ///     Console.WriteLine(article.Elements.Title);
    /// }
    /// </code>
    /// </example>
    public static IEnumerable<IEmbeddedContent<TModel>> GetEmbeddedContent<TModel>(
        this IRichTextContent richText)
    {
        ArgumentNullException.ThrowIfNull(richText);

        return richText.GetBlocks<IEmbeddedContent<TModel>>();
    }

    /// <summary>
    /// Filters a sequence of rich text blocks to the strongly-typed embedded content of a specific model
    /// type, <b>looking only at the blocks given and not at their children</b>.
    /// </summary>
    /// <remarks>
    /// For the blocks of a whole rich text element, including nested ones, use
    /// <see cref="GetEmbeddedContent{TModel}(IRichTextContent)"/> instead. Because
    /// <see cref="IRichTextContent"/> is itself a sequence of blocks, this method also binds on one - where
    /// it searches the top level only, which is rarely what is wanted.
    /// </remarks>
    /// <typeparam name="TModel">The model type to filter by.</typeparam>
    /// <param name="blocks">The sequence of rich text blocks to filter.</param>
    /// <returns>A sequence of strongly-typed embedded content matching the specified model type.</returns>
    /// <example>
    /// <code>
    /// // Get the coffee products embedded directly in a table cell, not those nested deeper
    /// var coffees = cell.Children
    ///     .GetEmbeddedContentOfType&lt;Coffee&gt;()
    ///     .Select(c => c.Elements);
    /// </code>
    /// </example>
    public static IEnumerable<IEmbeddedContent<TModel>> GetEmbeddedContentOfType<TModel>(
        this IEnumerable<IRichTextBlock> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);

        return blocks.OfType<IEmbeddedContent<TModel>>();
    }

    /// <summary>
    /// Extracts the strongly-typed elements from all embedded content of a specific model type in rich text.
    /// </summary>
    /// <typeparam name="TModel">The model type to extract.</typeparam>
    /// <param name="richText">The rich text content to process.</param>
    /// <returns>A sequence of strongly-typed element models.</returns>
    /// <example>
    /// <code>
    /// // Get all article element models directly
    /// var articleElements = richText.GetEmbeddedElements&lt;Article&gt;();
    /// foreach (var article in articleElements)
    /// {
    ///     Console.WriteLine(article.Title);
    /// }
    /// </code>
    /// </example>
    public static IEnumerable<TModel> GetEmbeddedElements<TModel>(
        this IRichTextContent richText)
    {
        ArgumentNullException.ThrowIfNull(richText);

        return richText
            .GetBlocks<IEmbeddedContent<TModel>>()
            .Select(e => e.Elements);
    }

    /// <summary>
    /// Gets all inline images from rich text content.
    /// </summary>
    /// <param name="richText">The rich text content to search.</param>
    /// <returns>An enumerable of all inline images.</returns>
    public static IEnumerable<IInlineImage> GetInlineImages(this IRichTextContent richText) => richText.GetBlocks<IInlineImage>();

    /// <summary>
    /// Parses a raw rich text element from JSON into structured <see cref="IRichTextContent"/>.
    /// For use with dynamic mode where elements are stored as <see cref="JsonElement"/>.
    /// </summary>
    /// <param name="richTextElement">The raw rich text element JSON from a dynamic content item's elements dictionary.</param>
    /// <param name="modularContent">Optional modular_content dictionary for embedded item resolution.
    /// Pass the ModularContent from the delivery response to enable embedded content resolution.</param>
    /// <param name="cancellationToken">A cancellation token to observe while parsing.</param>
    /// <returns>The parsed rich text content, or null if the element is not a rich text element or its JSON is malformed.</returns>
    /// <exception cref="InvalidOperationException">
    /// An embedded item or component has no <c>data-codename</c> attribute. The Delivery API always sends one.
    /// </exception>
    /// <remarks>
    /// Runs without a client, so inline image URLs are the API's own: the client's <c>CustomAssetDomain</c> is not applied.
    /// </remarks>
    /// <example>
    /// <code>
    /// // A listing read without a model keeps every element as JSON, and carries the modular content
    /// // the rich text's embedded items are resolved from.
    /// var result = await client.GetItems&lt;IDynamicElements&gt;().ExecuteAsync();
    ///
    /// foreach (var item in result.Value.Items)
    /// {
    ///     if (item.Elements.TryGetValue("body_copy", out var bodyElement))
    ///     {
    ///         var richText = await bodyElement.ParseRichTextAsync(result.Value.ModularContent);
    ///         if (richText is not null)
    ///         {
    ///             var html = await richText.ToHtmlAsync();
    ///             var images = richText.GetInlineImages();
    ///             var embedded = richText.GetEmbeddedContent();
    ///         }
    ///     }
    /// }
    /// </code>
    /// </example>
    public static async ValueTask<IRichTextContent?> ParseRichTextAsync(
        this JsonElement richTextElement,
        IReadOnlyDictionary<string, JsonElement>? modularContent = null,
        CancellationToken cancellationToken = default)
    {
        // Validate that we have a valid JSON object
        if (richTextElement.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        // Optionally validate it's actually a rich_text type
        if (richTextElement.TryGetProperty("type", out var typeEl) &&
            !string.Equals(typeEl.GetString(), "rich_text", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var codename = richTextElement.TryGetProperty("codename", out var codenameElement)
            ? codenameElement.GetString() ?? string.Empty
            : string.Empty;

        RichTextElementData elementData;
        try
        {
            elementData = RichTextElementEnvelopeReader.Read(richTextElement, codename);
        }
        catch (JsonException)
        {
            return null;
        }

        var getLinkedItem = CreateLinkedItemResolver(modularContent);

        // Nothing here is awaited. The method stays async so that a failure or a cancellation reaches the caller through
        // the returned task instead of being thrown by the call.
        return DefaultRichTextParser.Value.Convert(elementData, getLinkedItem, cancellationToken);
    }

    /// <summary>
    /// Creates a linked item resolver function for dynamic mode parsing.
    /// Resolves embedded content from the modular_content dictionary as ContentItem&lt;IDynamicElements&gt;.
    /// </summary>
    private static Func<string, object?> CreateLinkedItemResolver(
        IReadOnlyDictionary<string, JsonElement>? modularContent)
    {
        if (modularContent is null || modularContent.Count == 0)
        {
            return _ => null;
        }

        var resolvedItems = new Dictionary<string, IContentItem>(StringComparer.Ordinal);
        var jsonOptions = ContentItemDeserializerOptions.Value;

        return codename =>
        {
            // Check cache first
            if (resolvedItems.TryGetValue(codename, out var cached))
            {
                return cached;
            }

            // Look up in modular content
            if (!modularContent.TryGetValue(codename, out var itemJson))
            {
                return null;
            }

            try
            {
                var contentItem = JsonSerializer.Deserialize<ContentItem<IDynamicElements>>(itemJson, jsonOptions);

                if (contentItem is not null)
                {
                    resolvedItems[codename] = contentItem;
                }

                return contentItem;
            }
            catch (JsonException)
            {
                return null;
            }
        };
    }
}
