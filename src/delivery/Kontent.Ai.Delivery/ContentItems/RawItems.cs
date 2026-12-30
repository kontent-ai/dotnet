using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kontent.Ai.Delivery.ContentItems;

/// <summary>
/// What the API sends for items. They stay raw until <see cref="Mapping.ContentItemMapper"/> knows the model of each.
/// </summary>
internal sealed record RawItems
{
    [JsonPropertyName("items")]
    public required IReadOnlyList<JsonElement> Items { get; init; }

    [JsonPropertyName("modular_content")]
    public required IReadOnlyDictionary<string, JsonElement> ModularContent { get; init; }

    /// <summary>Sent for a listing only.</summary>
    [JsonPropertyName("pagination")]
    public Pagination? Pagination { get; init; }

    /// <summary>Of the next page of a feed, which sends it as a header.</summary>
    [JsonIgnore]
    public string? ContinuationToken { get; init; }
}

/// <summary>The response for a single item.</summary>
internal sealed record RawItem
{
    [JsonPropertyName("item")]
    public required JsonElement Item { get; init; }

    [JsonPropertyName("modular_content")]
    public required IReadOnlyDictionary<string, JsonElement> ModularContent { get; init; }
}
