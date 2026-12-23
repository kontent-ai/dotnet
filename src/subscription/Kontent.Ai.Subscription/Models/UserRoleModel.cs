namespace Kontent.Ai.Subscription.Models;

/// <summary>
/// A role a user has.
/// </summary>
public sealed record UserRoleModel
{
    /// <summary>The role's identifier.</summary>
    public required Guid Id { get; init; }

    /// <summary>The role's name.</summary>
    public required string Name { get; init; }

    /// <summary>The role's codename. Only the Project manager role has one.</summary>
    public string? Codename { get; init; }

    /// <summary>The languages the role applies to. Empty means the languages not assigned to another of the user's roles.</summary>
    public required IReadOnlyList<UserRoleLanguageModel> Languages { get; init; }
}
