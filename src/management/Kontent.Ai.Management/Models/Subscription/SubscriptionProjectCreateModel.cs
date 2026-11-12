namespace Kontent.Ai.Management.Models.Subscription;

/// <summary>
/// Payload for creating a project in the subscription.
/// </summary>
public sealed record SubscriptionProjectCreateModel
{
    /// <summary>
    /// Project name.
    /// </summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>
    /// The data center the project is created in. See <see cref="SubscriptionProjectLocations"/> for the known values.
    /// </summary>
    [JsonPropertyName("location_id")]
    public required string LocationId { get; init; }
}
