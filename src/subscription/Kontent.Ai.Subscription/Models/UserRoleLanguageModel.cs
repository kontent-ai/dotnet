namespace Kontent.Ai.Subscription.Models;

/// <summary>
/// A language a role applies to.
/// </summary>
public sealed record UserRoleLanguageModel
{
    /// <summary>The language's identifier.</summary>
    public required Guid Id { get; init; }

    /// <summary>The language's name.</summary>
    public required string Name { get; init; }

    /// <summary>The language's codename.</summary>
    public required string Codename { get; init; }

    /// <summary>The language's external id, when it has one.</summary>
    public string? ExternalId { get; init; }

    /// <summary>Whether the language is active.</summary>
    public required bool IsActive { get; init; }
}
