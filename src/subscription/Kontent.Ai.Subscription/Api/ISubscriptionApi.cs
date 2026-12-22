namespace Kontent.Ai.Subscription.Api;

internal interface ISubscriptionApi
{
    [Get("/projects")]
    Task<IApiResponse<ProjectListingResponse>> ListProjectsAsync(
        [Header("x-continuation")] string? continuationToken,
        CancellationToken cancellationToken);

    [Get("/projects/{projectId}")]
    Task<IApiResponse<ProjectModel>> GetProjectAsync(Guid projectId, CancellationToken cancellationToken);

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
}
