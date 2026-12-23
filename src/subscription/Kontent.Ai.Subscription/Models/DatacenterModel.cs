namespace Kontent.Ai.Subscription.Models;

/// <summary>
/// A datacenter the subscription can create projects in.
/// </summary>
public sealed record DatacenterModel
{
    /// <summary>The datacenter's identifier, such as <c>eu-01</c>.</summary>
    public required string Id { get; init; }

    /// <summary>The datacenter's display name.</summary>
    public required string Name { get; init; }
}
