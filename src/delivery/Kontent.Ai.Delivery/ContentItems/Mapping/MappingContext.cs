using System.Text.Json;

namespace Kontent.Ai.Delivery.ContentItems.Mapping;

/// <summary>
/// State of mapping the items of one response: the modular content links are resolved from, the instance each
/// codename has, and the items whose elements are still to be mapped.
/// </summary>
internal sealed class MappingContext
{
    /// <summary>
    /// Raw modular_content from API response for linked item resolution.
    /// </summary>
    public IReadOnlyDictionary<string, JsonElement> ModularContent { get; init; } = new Dictionary<string, JsonElement>();

    /// <summary>
    /// Default asset rendition preset to apply when mapping asset URLs.
    /// </summary>
    public string? DefaultRenditionPreset { get; init; }

    /// <summary>
    /// Custom domain for asset URL rewriting. When set, asset URL hosts are replaced with this domain.
    /// </summary>
    public Uri? CustomAssetDomain { get; init; }

    /// <summary>
    /// The one instance per codename. An item is added before its elements are mapped, so links and cycles share it.
    /// </summary>
    public Dictionary<string, IContentItem> Items { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Items whose elements are still to be mapped, with their JSON. A queue, not recursion: a chain of links must not grow the stack.
    /// </summary>
    public Queue<(IContentItem Item, JsonElement Json)> Pending { get; } = new();

    /// <summary>
    /// Cancellation token, checked between items, elements and rich text blocks.
    /// </summary>
    public CancellationToken CancellationToken { get; init; }

    public void Add(IContentItem item, JsonElement json)
    {
        Items.TryAdd(item.System.Codename, item);
        Pending.Enqueue((item, json));
    }
}
