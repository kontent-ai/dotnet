using System.Text.Json;

namespace Kontent.Ai.Delivery.ContentItems.Mapping;

/// <summary>
/// State container for content item mapping operations.
/// Holds the modular content for linked item resolution and the cycle detection / memoization state.
/// </summary>
internal sealed class MappingContext
{
    /// <summary>
    /// Raw modular_content from API response for linked item resolution.
    /// </summary>
    public IReadOnlyDictionary<string, JsonElement>? ModularContent { get; init; }

    /// <summary>
    /// Default asset rendition preset to apply when mapping asset URLs.
    /// </summary>
    public string? DefaultRenditionPreset { get; init; }

    /// <summary>
    /// Custom domain for asset URL rewriting. When set, asset URL hosts are replaced with this domain.
    /// </summary>
    public Uri? CustomAssetDomain { get; init; }

    /// <summary>
    /// Items currently being hydrated: codename -> instance.
    /// Enables returning the same instance during circular reference detection,
    /// creating proper C# circular references in the object graph.
    /// </summary>
    public Dictionary<string, object> ItemsBeingHydrated { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Memoization: fully hydrated linked items.
    /// Avoids re-mapping the same linked item multiple times within a request.
    /// </summary>
    public Dictionary<string, object> ResolvedItems { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Cancellation token, checked between items, elements and rich text blocks.
    /// </summary>
    public CancellationToken CancellationToken { get; init; }
}
