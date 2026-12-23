namespace Kontent.Ai.Subscription.Models;

/// <summary>
/// A project in the subscription.
/// </summary>
public sealed record ProjectModel
{
    /// <summary>The project's identifier. It is not an environment id.</summary>
    public required Guid Id { get; init; }

    /// <summary>The project's name. Several projects can have the same one.</summary>
    public required string Name { get; init; }

    /// <summary>Whether the project is active. <c>false</c> when it is archived.</summary>
    public required bool IsActive { get; init; }

    /// <summary>The datacenter that hosts the project.</summary>
    public required DatacenterReference Datacenter { get; init; }

    /// <summary>The project's environments.</summary>
    public required IReadOnlyList<ProjectEnvironmentModel> Environments { get; init; }
}
