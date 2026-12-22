namespace Kontent.Ai.Subscription.Models;

/// <summary>
/// Refers to a datacenter by its identifier.
/// </summary>
public sealed record DatacenterReference
{
    /// <summary>The datacenter's identifier, such as <c>eu-01</c>.</summary>
    public required string Id { get; init; }
}
