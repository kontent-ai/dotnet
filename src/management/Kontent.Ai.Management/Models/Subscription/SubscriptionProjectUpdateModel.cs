namespace Kontent.Ai.Management.Models.Subscription;

/// <summary>
/// Payload for renaming a project in the subscription.
/// </summary>
public sealed record SubscriptionProjectUpdateModel
{
    /// <summary>
    /// New project name.
    /// </summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }
}
