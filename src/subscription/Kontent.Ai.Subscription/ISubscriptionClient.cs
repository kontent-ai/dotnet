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
    /// Creates a project.
    /// </summary>
    /// <remarks>
    /// The SDK does not resend a create that may have reached the API, so a failed call can still have created the
    /// project. <see cref="SubscriptionResult{T}.StatusCode"/> tells the cases apart:
    /// <list type="bullet">
    /// <item><description>4xx except 408: the project was not created.</description></item>
    /// <item><description>2xx: the project was created, but the response could not be read. Do not repeat the call. The
    /// error message contains the project's URL if the API sent it.</description></item>
    /// <item><description>408, 5xx or <c>null</c>: unknown. A project with the same name proves nothing, because names are
    /// not unique. If you listed the project ids before the call, a new id with that name is most likely this
    /// project, unless someone else created one at the same time.</description></item>
    /// </list>
    /// This assumes the default retries. A pipeline set with <see cref="ISubscriptionClientBuilder.ConfigureResilience"/>
    /// can resend a create and end up with two projects.
    /// </remarks>
    /// <param name="project">The project to create.</param>
    /// <param name="cancellationToken">Cancels the request. The project may be created anyway.</param>
    Task<SubscriptionResult<ProjectModel>> CreateProjectAsync(ProjectCreateModel project, CancellationToken cancellationToken = default);

    /// <summary>
    /// Renames a project. The API refuses to rename an archived one.
    /// </summary>
    /// <param name="projectId">The project's id, not the id of one of its environments.</param>
    /// <param name="project">The changes.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<SubscriptionResult<ProjectModel>> UpdateProjectAsync(Guid projectId, ProjectUpdateModel project, CancellationToken cancellationToken = default);

    /// <summary>
    /// Archives a project. <b>This deletes all its environments except production.</b>
    /// </summary>
    /// <remarks>
    /// Archiving also deactivates all languages except the default one and revokes pending invitations.
    /// <see cref="RestoreProjectAsync"/> brings none of this back.
    /// <para>
    /// When the call fails with status 408, 5xx or <c>null</c>, the project may be archived only in part. The SDK does
    /// not resend it, because a repeat can succeed without finishing the work. <see cref="GetProjectAsync"/> shows
    /// whether the project is archived and which environments are left.
    /// </para>
    /// </remarks>
    /// <param name="projectId">The project's id, not the id of one of its environments.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<SubscriptionResult> ArchiveProjectAsync(Guid projectId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Restores an archived project with its production environment.
    /// </summary>
    /// <remarks>
    /// Only subscription admins are active in the restored project. The API refuses to restore a project over the
    /// plan's project limit.
    /// <para>
    /// When the call fails with status 408, 5xx or <c>null</c>, the project may be restored only in part. The SDK does
    /// not resend it, because a repeat can succeed without finishing the work.
    /// </para>
    /// </remarks>
    /// <param name="projectId">The project's id, not the id of one of its environments.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<SubscriptionResult> RestoreProjectAsync(Guid projectId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a project with all its environments. The API cannot restore it.
    /// </summary>
    /// <remarks>
    /// The SDK does not resend a delete that may have reached the API. When the call fails with status 408, 5xx or
    /// <c>null</c>, the project may be deleted: <see cref="GetProjectAsync"/> then fails with status 404.
    /// </remarks>
    /// <param name="projectId">The project's id, not the id of one of its environments.</param>
    /// <param name="cancellationToken">Cancels the request. The project may be deleted anyway.</param>
    Task<SubscriptionResult> DeleteProjectAsync(Guid projectId, CancellationToken cancellationToken = default);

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

    /// <summary>
    /// Activates a user in <b>all</b> of the subscription's projects they were invited to.
    /// </summary>
    /// <remarks>
    /// The API refuses this for subscription admins and for users with a pending invitation.
    /// </remarks>
    /// <param name="user">The user's id or email.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<SubscriptionResult> ActivateUserAsync(UserIdentifier user, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deactivates a user in <b>all</b> of the subscription's projects.
    /// </summary>
    /// <remarks>
    /// The API refuses this for subscription admins, for users with a pending invitation and for the API key's own user.
    /// </remarks>
    /// <param name="user">The user's id or email.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<SubscriptionResult> DeactivateUserAsync(UserIdentifier user, CancellationToken cancellationToken = default);
}
