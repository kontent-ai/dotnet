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
    /// The datacenter the project is created in. <see cref="IManagementClient.ListSubscriptionDatacentersAsync"/> lists
    /// the datacenters available to the subscription.
    /// </summary>
    [JsonPropertyName("datacenter")]
    public required SubscriptionDatacenterReference Datacenter { get; init; }
}
