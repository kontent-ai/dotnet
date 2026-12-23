namespace Kontent.Ai.Subscription.Models;

/// <summary>
/// A user's access to one environment.
/// </summary>
public sealed record UserEnvironmentModel
{
    /// <summary>The environment's identifier.</summary>
    public required Guid Id { get; init; }

    /// <summary>The environment's name.</summary>
    public required string Name { get; init; }

    /// <summary>Whether the user is active in the environment.</summary>
    public required bool IsUserActive { get; init; }

    /// <summary>When the user last accessed the environment, in UTC. <c>null</c> when they never did.</summary>
    public DateTime? LastActivityAt { get; init; }

    /// <summary>The collections the user can access, and the roles they have there.</summary>
    public required IReadOnlyList<UserCollectionGroupModel> CollectionGroups { get; init; }
}
