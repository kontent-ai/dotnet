namespace Kontent.Ai.Subscription.Models;

/// <summary>
/// A project the user was invited to.
/// </summary>
public sealed record UserProjectModel
{
    /// <summary>The project's identifier.</summary>
    public required Guid Id { get; init; }

    /// <summary>The project's name.</summary>
    public required string Name { get; init; }

    /// <summary>The project's environments the user was invited to.</summary>
    public required IReadOnlyList<UserEnvironmentModel> Environments { get; init; }
}
