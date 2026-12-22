namespace Kontent.Ai.Subscription.Models;

/// <summary>
/// The roles a user has in a set of collections.
/// </summary>
public sealed record UserCollectionGroupModel
{
    /// <summary>The collections. Empty means any collection.</summary>
    public required IReadOnlyList<CollectionReference> Collections { get; init; }

    /// <summary>The user's roles in these collections.</summary>
    public required IReadOnlyList<UserRoleModel> Roles { get; init; }
}
