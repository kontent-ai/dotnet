namespace Kontent.Ai.Subscription.Api;

internal interface ISubscriptionApi
{
    [Get("/projects")]
    Task<IApiResponse<ProjectListingResponse>> ListProjectsAsync(
        [Header("x-continuation")] string? continuationToken,
        CancellationToken cancellationToken);

    [Get("/projects/{projectId}")]
    Task<IApiResponse<ProjectModel>> GetProjectAsync(Guid projectId, CancellationToken cancellationToken);

    [Post("/projects")]
    Task<IApiResponse<ProjectModel>> CreateProjectAsync([Body] ProjectCreateModel project, CancellationToken cancellationToken);

    [Put("/projects/{projectId}")]
    Task<IApiResponse<ProjectModel>> UpdateProjectAsync(Guid projectId, [Body] ProjectUpdateModel project, CancellationToken cancellationToken);

    [Put("/projects/{projectId}/archive")]
    Task<IApiResponse> ArchiveProjectAsync(Guid projectId, CancellationToken cancellationToken);

    [Put("/projects/{projectId}/restore")]
    Task<IApiResponse> RestoreProjectAsync(Guid projectId, CancellationToken cancellationToken);

    [Delete("/projects/{projectId}")]
    Task<IApiResponse> DeleteProjectAsync(Guid projectId, CancellationToken cancellationToken);

    [Get("/datacenters")]
    Task<IApiResponse<IReadOnlyList<DatacenterModel>>> ListDatacentersAsync(CancellationToken cancellationToken);

    [Get("/users")]
    Task<IApiResponse<UserListingResponse>> ListUsersAsync(
        [Header("x-continuation")] string? continuationToken,
        CancellationToken cancellationToken);

    [Get("/users/{id}")]
    Task<IApiResponse<UserModel>> GetUserByIdAsync(string id, CancellationToken cancellationToken);

    [Get("/users/email/{email}")]
    Task<IApiResponse<UserModel>> GetUserByEmailAsync(string email, CancellationToken cancellationToken);

    [Put("/users/{id}/activate")]
    Task<IApiResponse> ActivateUserByIdAsync(string id, CancellationToken cancellationToken);

    [Put("/users/email/{email}/activate")]
    Task<IApiResponse> ActivateUserByEmailAsync(string email, CancellationToken cancellationToken);

    [Put("/users/{id}/deactivate")]
    Task<IApiResponse> DeactivateUserByIdAsync(string id, CancellationToken cancellationToken);

    [Put("/users/email/{email}/deactivate")]
    Task<IApiResponse> DeactivateUserByEmailAsync(string email, CancellationToken cancellationToken);
}
