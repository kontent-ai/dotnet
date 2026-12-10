namespace Kontent.Ai.Management.Models.Subscription;

/// <summary>
/// A datacenter the subscription can create projects in.
/// </summary>
public sealed record SubscriptionDatacenterModel
{
    /// <summary>
    /// Datacenter ID, such as <c>eu-01</c>. Use it in <see cref="SubscriptionProjectCreateModel.Datacenter"/>.
    /// </summary>
    [JsonPropertyName("id")]
    public required string Id { get; init; }

    /// <summary>
    /// Datacenter display name.
    /// </summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }
}
