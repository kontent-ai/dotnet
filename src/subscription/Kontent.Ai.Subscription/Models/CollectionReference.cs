namespace Kontent.Ai.Subscription.Models;

/// <summary>
/// Refers to a collection by its identifier.
/// </summary>
public sealed record CollectionReference
{
    /// <summary>The collection's identifier.</summary>
    public required Guid Id { get; init; }
}
