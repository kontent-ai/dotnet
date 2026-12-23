namespace Kontent.Ai.Subscription.Models;

/// <summary>
/// The changes to a project.
/// </summary>
public sealed record ProjectUpdateModel
{
    /// <summary>The project's new name. It does not have to be unique.</summary>
    public required string Name { get; init; }
}
