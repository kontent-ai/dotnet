namespace Kontent.Ai.Subscription.Models;

/// <summary>
/// An environment of a project.
/// </summary>
public sealed record ProjectEnvironmentModel
{
    /// <summary>The environment's identifier, which the other Kontent.ai APIs and SDKs ask for.</summary>
    public required Guid Id { get; init; }

    /// <summary>The environment's name.</summary>
    public required string Name { get; init; }

    /// <summary>Whether this is the project's production environment.</summary>
    public required bool IsProduction { get; init; }
}
