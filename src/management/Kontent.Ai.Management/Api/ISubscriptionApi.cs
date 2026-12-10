using Kontent.Ai.Management.Models.Subscription;

namespace Kontent.Ai.Management.Api;

/// <summary>
/// Refit definition of the subscription-scoped Management API v2 endpoints (<c>/v2/subscriptions/{subscriptionId}/…</c>).
/// Registered against the subscription base address; the environment-scoped endpoints live on
/// <see cref="IManagementApi"/>.
/// </summary>
internal interface ISubscriptionApi
{
    /// <summary>Lists one page of the subscription's projects.</summary>
    /// <param name="continuationToken">Continuation token from a previous page's response; <c>null</c> for the first page.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    [Get("/projects")]
    internal Task<IApiResponse<SubscriptionProjectListingResponseServerModel>> ListSubscriptionProjectsInternalAsync(
        [Header("x-continuation")] string? continuationToken = null,
        CancellationToken cancellationToken = default);

    /// <summary>Gets a single subscription project.</summary>
    /// <param name="projectId">The project id.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    [Get("/projects/{projectId}")]
    internal Task<IApiResponse<SubscriptionProjectModel>> GetSubscriptionProjectInternalAsync(
        Guid projectId,
        CancellationToken cancellationToken = default);

    /// <summary>Creates a project in the subscription.</summary>
    /// <param name="project">The project to create.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    [Post("/projects")]
    internal Task<IApiResponse<SubscriptionProjectModel>> CreateSubscriptionProjectInternalAsync(
        [Body] SubscriptionProjectCreateModel project,
        CancellationToken cancellationToken = default);

    /// <summary>Renames a subscription project.</summary>
    /// <param name="projectId">The project id.</param>
    /// <param name="project">The new project properties.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    [Put("/projects/{projectId}")]
    internal Task<IApiResponse<SubscriptionProjectModel>> UpdateSubscriptionProjectInternalAsync(
        Guid projectId,
        [Body] SubscriptionProjectUpdateModel project,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes a subscription project.</summary>
    /// <param name="projectId">The project id.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    [Delete("/projects/{projectId}")]
    internal Task<IApiResponse> DeleteSubscriptionProjectInternalAsync(
        Guid projectId,
        CancellationToken cancellationToken = default);

    /// <summary>Archives a subscription project.</summary>
    /// <param name="projectId">The project id.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    [Put("/projects/{projectId}/archive")]
    internal Task<IApiResponse> ArchiveSubscriptionProjectInternalAsync(
        Guid projectId,
        CancellationToken cancellationToken = default);

    /// <summary>Restores an archived subscription project.</summary>
    /// <param name="projectId">The project id.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    [Put("/projects/{projectId}/restore")]
    internal Task<IApiResponse> RestoreSubscriptionProjectInternalAsync(
        Guid projectId,
        CancellationToken cancellationToken = default);

    /// <summary>Lists the datacenters the subscription can create projects in. The listing is not paginated.</summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    [Get("/datacenters")]
    internal Task<IApiResponse<IReadOnlyList<SubscriptionDatacenterModel>>> ListSubscriptionDatacentersInternalAsync(
        CancellationToken cancellationToken = default);

    /// <summary>Lists one page of the subscription's users.</summary>
    /// <param name="continuationToken">Continuation token from a previous page's response; <c>null</c> for the first page.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    [Get("/users")]
    internal Task<IApiResponse<SubscriptionUserListingResponseServerModel>> ListSubscriptionUsersInternalAsync(
        [Header("x-continuation")] string? continuationToken = null,
        CancellationToken cancellationToken = default);

    /// <summary>Gets a single subscription user.</summary>
    /// <param name="userIdentifier">The user identifier path segment (<c>{id}</c> or <c>email/{email}</c>).</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    [Get("/users/{**userIdentifier}")]
    internal Task<IApiResponse<SubscriptionUserModel>> GetSubscriptionUserInternalAsync(
        string userIdentifier,
        CancellationToken cancellationToken = default);

    /// <summary>Activates a subscription user.</summary>
    /// <param name="userIdentifier">The user identifier path segment (<c>{id}</c> or <c>email/{email}</c>).</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    [Put("/users/{**userIdentifier}/activate")]
    internal Task<IApiResponse> ActivateSubscriptionUserInternalAsync(
        string userIdentifier,
        CancellationToken cancellationToken = default);

    /// <summary>Deactivates a subscription user.</summary>
    /// <param name="userIdentifier">The user identifier path segment (<c>{id}</c> or <c>email/{email}</c>).</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    [Put("/users/{**userIdentifier}/deactivate")]
    internal Task<IApiResponse> DeactivateSubscriptionUserInternalAsync(
        string userIdentifier,
        CancellationToken cancellationToken = default);
}
