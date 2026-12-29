using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Text;

namespace Kontent.Ai.Delivery.ContentItems.RichText.Resolution;

/// <inheritdoc cref="IHtmlResolver" />
internal sealed class HtmlResolver(
    BlockResolver<ITextNode> textNodeResolver,
    BlockResolver<IInlineImage> inlineImageResolver,
    BlockResolver<IHtmlNode> defaultHtmlNodeResolver,
    IReadOnlyList<(HtmlNodePredicate Predicate, BlockResolver<IHtmlNode> Resolver)> conditionalHtmlNodeResolvers,
    BlockResolver<IContentItemLink>? contentItemLinkResolver,
    FrozenDictionary<string, BlockResolver<IContentItemLink>> contentItemLinkResolvers,
    FrozenDictionary<Type, Func<IEmbeddedContent, ValueTask<string>>> typeBasedContentResolvers,
    FrozenDictionary<string, Func<IEmbeddedContent, ValueTask<string>>> embeddedContentResolvers,
    Func<IEmbeddedContent, ValueTask<string>>? fallbackContentResolver,
    bool throwOnMissingResolver) : IHtmlResolver
{
    public ValueTask<string> ResolveAsync(IRichTextContent richText, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(richText);

        return ResolveChildrenAsync(richText, cancellationToken);
    }

    private async ValueTask<string> ResolveChildrenAsync(IEnumerable<IRichTextBlock> children, CancellationToken cancellationToken)
    {
        Func<IEnumerable<IRichTextBlock>, ValueTask<string>> resolveChildren = nested => ResolveChildrenAsync(nested, cancellationToken);

        var builder = new StringBuilder();
        foreach (var child in children)
        {
            cancellationToken.ThrowIfCancellationRequested();
            builder.Append(await ResolveBlockAsync(child, resolveChildren).ConfigureAwait(false));
        }

        cancellationToken.ThrowIfCancellationRequested();
        return builder.ToString();
    }

    private ValueTask<string> ResolveBlockAsync(
        IRichTextBlock block,
        Func<IEnumerable<IRichTextBlock>, ValueTask<string>> resolveChildren) => block switch
        {
            IHtmlNode htmlNode => ResolveHtmlNodeAsync(htmlNode, resolveChildren),

            ITextNode textNode => textNodeResolver(textNode, NoChildren),

            IInlineImage image => inlineImageResolver(image, NoChildren),

            // Content item link resolution - type-specific takes precedence
            IContentItemLink { Metadata.ContentTypeCodename: { } contentType } link
                when contentItemLinkResolvers.TryGetValue(contentType, out var typeResolver)
                => typeResolver(link, resolveChildren),

            // Fallback to global content item link resolver
            IContentItemLink link when contentItemLinkResolver is not null
                => contentItemLinkResolver(link, resolveChildren),

            // No resolver found for content item link
            IContentItemLink link => throwOnMissingResolver
                ? throw new InvalidOperationException($"No resolver registered for IContentItemLink (type: {link.Metadata?.ContentTypeCodename ?? "unknown"}, item ID: {link.ItemId})")
                : ValueTask.FromResult(
                    $"<!-- [Kontent.ai SDK] Missing resolver for link to a content type: \"{link.Metadata?.ContentTypeCodename ?? "unknown"}\" (item ID: {link.ItemId}) -->"),

            // Embedded content (components/linked items) - type-based dispatch takes precedence
            IEmbeddedContent content => ResolveEmbeddedContentAsync(content),

            _ => throw new InvalidOperationException($"Unknown block type: {block.GetType().Name}")
        };

    // Text nodes and inline images are leaves, so their resolvers are handed a child resolver that
    // has nothing to walk.
    private static ValueTask<string> NoChildren(IEnumerable<IRichTextBlock> children) => ValueTask.FromResult(string.Empty);

    // First matching registration wins, including tag registrations.
    private ValueTask<string> ResolveHtmlNodeAsync(IHtmlNode node, Func<IEnumerable<IRichTextBlock>, ValueTask<string>> resolveChildren)
    {
        var resolver = conditionalHtmlNodeResolvers.FirstOrDefault(candidate => candidate.Predicate(node)).Resolver
            ?? defaultHtmlNodeResolver;

        return resolver(node, resolveChildren);
    }

    private ValueTask<string> ResolveEmbeddedContentAsync(IEmbeddedContent content)
    {
        // Priority 1: Type-based resolver (for strongly-typed embedded content)
        if (TryGetEmbeddedContentModelType(content, out var modelType) &&
            typeBasedContentResolvers.TryGetValue(modelType, out var typeResolver))
        {
            return typeResolver(content);
        }

        // Priority 2: Codename-based resolver
        if (embeddedContentResolvers.TryGetValue(content.System.Type, out var codenameResolver))
        {
            return codenameResolver(content);
        }

        // Priority 3: Fallback resolver
        if (fallbackContentResolver is not null)
        {
            return fallbackContentResolver(content);
        }

        // Priority 4: Missing resolver handling
        return throwOnMissingResolver
            ? throw new InvalidOperationException($"No resolver registered for embedded content type: {content.System.Type}")
            : ValueTask.FromResult(
                $"<!-- [Kontent.ai SDK] Missing resolver for embedded content of type \"{content.System.Type}\" (item: {content.System.Id}, codename: {content.System.Codename}) -->");
    }

    /// <remarks>
    /// A block's model type never changes, but <see cref="Type.GetInterfaces"/> allocates an array on every
    /// call - once per embedded block per resolve, in the render path. Cached across resolvers: the answer
    /// depends on the block type alone, and the set of content item types an application maps is bounded.
    /// </remarks>
    private static readonly ConcurrentDictionary<Type, Type?> EmbeddedContentModelTypes = new();

    private static bool TryGetEmbeddedContentModelType(IEmbeddedContent content, out Type modelType)
    {
        modelType = EmbeddedContentModelTypes.GetOrAdd(content.GetType(), static blockType =>
            Array.Find(
                blockType.GetInterfaces(),
                candidate => candidate.IsGenericType && candidate.GetGenericTypeDefinition() == typeof(IEmbeddedContent<>))
            ?.GetGenericArguments()[0])!;

        return modelType is not null;
    }
}
