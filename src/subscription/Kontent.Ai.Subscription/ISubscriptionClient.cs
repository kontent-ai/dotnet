namespace Kontent.Ai.Subscription;

/// <summary>
/// Client for the Kontent.ai Subscription API.
/// </summary>
/// <remarks>
/// A failed call returns a failed result instead of throwing. Only cancellation, invalid arguments and invalid
/// configuration throw. New API operations are added to this interface in minor releases, so implement it by
/// hand only where that is acceptable.
/// </remarks>
public interface ISubscriptionClient
{
    /// <summary>
    /// Lists all projects in the subscription, including archived ones.
    /// </summary>
    /// <remarks>
    /// Reads every page. If one of them fails, the whole call fails.
    /// </remarks>
    /// <param name="cancellationToken">Cancels the listing.</param>
    Task<SubscriptionResult<IReadOnlyList<ProjectModel>>> ListProjectsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists one page of the projects in the subscription, including archived ones.
    /// </summary>
    /// <param name="continuationToken">The previous page's <see cref="ListingPage{T}.ContinuationToken"/>, or <c>null</c> for the first page.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<SubscriptionResult<ListingPage<ProjectModel>>> ListProjectsPageAsync(string? continuationToken = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a project.
    /// </summary>
    /// <param name="projectId">The project's id, not the id of one of its environments.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<SubscriptionResult<ProjectModel>> GetProjectAsync(Guid projectId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists the datacenters the subscription can create projects in.
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<SubscriptionResult<IReadOnlyList<DatacenterModel>>> ListDatacentersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists all users of the subscription's projects, with their access to environments, collections and languages.
    /// </summary>
    /// <remarks>
    /// Reads every page. If one of them fails, the whole call fails.
    /// </remarks>
    /// <param name="cancellationToken">Cancels the listing.</param>
    Task<SubscriptionResult<IReadOnlyList<UserModel>>> ListUsersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists one page of the users of the subscription's projects.
    /// </summary>
    /// <param name="continuationToken">The previous page's <see cref="ListingPage{T}.ContinuationToken"/>, or <c>null</c> for the first page.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<SubscriptionResult<ListingPage<UserModel>>> ListUsersPageAsync(string? continuationToken = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets a user, with their access to environments, collections and languages.
    /// </summary>
    /// <remarks>
    /// The call fails with status 404 when the user does not exist. It fails with a 2xx status when the user exists
    /// but is in none of the subscription's active projects, because the API then answers without a user.
    /// </remarks>
    /// <param name="user">The user's id or email.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<SubscriptionResult<UserModel>> GetUserAsync(UserIdentifier user, CancellationToken cancellationToken = default);
}
