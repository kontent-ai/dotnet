namespace Kontent.Ai.Management.Models.Content;

/// <summary>
/// Reference to an asset. Asset element values take <see cref="Id"/> or <see cref="ExternalId"/>; reads return
/// <see cref="Id"/> only.
/// </summary>
public sealed record AssetReference
{
    /// <summary>Asset identifier (GUID). Populated on inbound responses.</summary>
    [JsonPropertyName("id")]
    public Guid? Id { get; init; }

    /// <summary>Asset codename. Only <see cref="RichTextBuilder.Asset"/> accepts it.</summary>
    [JsonPropertyName("codename")]
    public string? Codename { get; init; }

    /// <summary>External identifier supplied by the consumer when the asset was created. Optional outbound identifier.</summary>
    [JsonPropertyName("external_id")]
    public string? ExternalId { get; init; }

    /// <summary>
    /// Renditions to attach. <c>null</c> omits the property (existing renditions are left unchanged); an empty list
    /// removes them; otherwise sets them (max one). When any asset in an element specifies renditions, every asset in
    /// that element must specify the property too. The API enforces this, not the SDK.
    /// </summary>
    [JsonPropertyName("renditions")]
    public IReadOnlyList<RenditionReference>? Renditions { get; init; }
}
