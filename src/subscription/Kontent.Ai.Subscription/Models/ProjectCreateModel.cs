namespace Kontent.Ai.Subscription.Models;

/// <summary>
/// The project to create.
/// </summary>
public sealed record ProjectCreateModel
{
    /// <summary>The project's name. It does not have to be unique.</summary>
    public required string Name { get; init; }

    /// <summary>
    /// The datacenter to host the project, one of those <see cref="ISubscriptionClient.ListDatacentersAsync"/> returns.
    /// </summary>
    public required DatacenterReference Datacenter { get; init; }
}
