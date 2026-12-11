namespace Kontent.Ai.Management.Models.Content;

/// <summary>
/// Reference to an asset. In an asset element value the MAPI accepts <see cref="Id"/> or <see cref="ExternalId"/> on
/// writes and returns <see cref="Id"/> only on reads. <see cref="RichTextBuilder.Asset"/> also accepts
/// <see cref="Codename"/>.
/// </summary>
public sealed record AssetReference
{
    /// <summary>Asset identifier (GUID). Populated on inbound responses.</summary>
    [JsonPropertyName("id")]
    public Guid? Id { get; init; }

    /// <summary>Asset codename. Rich text only: an asset element value rejects it with <c>400</c>.</summary>
    [JsonPropertyName("codename")]
    public string? Codename { get; init; }

    /// <summary>External identifier supplied by the consumer when the asset was created. Optional outbound identifier.</summary>
    [JsonPropertyName("external_id")]
    public string? ExternalId { get; init; }

    /// <summary>
    /// Renditions to attach in an asset element value; <see cref="RichTextBuilder.Asset"/> ignores them. <c>null</c>
    /// omits the property (existing renditions are left unchanged); an empty list removes them; otherwise sets them
    /// (max one). When any asset in an element specifies renditions, every asset in that element must specify the
    /// property too; the API enforces this, not the SDK.
    /// </summary>
    [JsonPropertyName("renditions")]
    public IReadOnlyList<RenditionReference>? Renditions { get; init; }
}
