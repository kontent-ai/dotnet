namespace Kontent.Ai.Subscription.Models;

/// <summary>
/// A user of the subscription's projects.
/// </summary>
public sealed record UserModel
{
    /// <summary>The user's identifier. It is not a GUID.</summary>
    public required string Id { get; init; }

    /// <summary>The user's first name. <c>null</c> when the user has not filled it in, for example before accepting an invitation.</summary>
    public string? FirstName { get; init; }

    /// <summary>The user's last name. <c>null</c> when the user has not filled it in, for example before accepting an invitation.</summary>
    public string? LastName { get; init; }

    /// <summary>The user's email address.</summary>
    public required string Email { get; init; }

    /// <summary>Whether the user has yet to accept an invitation.</summary>
    public required bool HasPendingInvitation { get; init; }

    /// <summary>The projects the user was invited to, without archived ones.</summary>
    public required IReadOnlyList<UserProjectModel> Projects { get; init; }
}
