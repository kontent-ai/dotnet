namespace Kontent.Ai.Management.Models.Subscription;

/// <summary>
/// Reference to a datacenter by its ID, such as <c>eu-01</c>.
/// </summary>
public sealed record SubscriptionDatacenterReference
{
    /// <summary>
    /// Datacenter ID. The API matches it case-insensitively.
    /// </summary>
    [JsonPropertyName("id")]
    public required string Id { get; init; }
}
