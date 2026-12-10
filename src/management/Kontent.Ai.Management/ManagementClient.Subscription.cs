using Kontent.Ai.Management.Api;
using Kontent.Ai.Management.Extensions;
using Kontent.Ai.Management.Models.Subscription;

namespace Kontent.Ai.Management;

public partial class ManagementClient
{
    /// <inheritdoc />
    public Task<IManagementResult<IReadOnlyList<SubscriptionProjectModel>>> ListSubscriptionProjectsAsync(CancellationToken cancellationToken = default)
        => PageEnumerator.CollectAsync<SubscriptionProjectListingResponseServerModel, SubscriptionProjectModel>(
            SubscriptionApi.ListSubscriptionProjectsInternalAsync,
            page => page.Projects,
            page => page.Pagination?.Token,
            cancellationToken);

    /// <inheritdoc />
    public Task<IManagementResult<SubscriptionProjectModel>> GetSubscriptionProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        return SubscriptionApi.GetSubscriptionProjectInternalAsync(projectId, cancellationToken).ToManagementResultAsync();
    }

    /// <inheritdoc />
    public Task<IManagementResult<SubscriptionProjectModel>> CreateSubscriptionProjectAsync(SubscriptionProjectCreateModel project, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);

        return SubscriptionApi.CreateSubscriptionProjectInternalAsync(project, cancellationToken).ToManagementResultAsync();
    }

    /// <inheritdoc />
    public Task<IManagementResult<SubscriptionProjectModel>> UpdateSubscriptionProjectAsync(Guid projectId, SubscriptionProjectUpdateModel project, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);

        return SubscriptionApi.UpdateSubscriptionProjectInternalAsync(projectId, project, cancellationToken).ToManagementResultAsync();
    }

    /// <inheritdoc />
    public Task<IManagementResult> DeleteSubscriptionProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        return SubscriptionApi.DeleteSubscriptionProjectInternalAsync(projectId, cancellationToken).ToManagementResultAsync();
    }

    /// <inheritdoc />
    public Task<IManagementResult> ArchiveSubscriptionProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        return SubscriptionApi.ArchiveSubscriptionProjectInternalAsync(projectId, cancellationToken).ToManagementResultAsync();
    }

    /// <inheritdoc />
    public Task<IManagementResult> RestoreSubscriptionProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        return SubscriptionApi.RestoreSubscriptionProjectInternalAsync(projectId, cancellationToken).ToManagementResultAsync();
    }

    /// <inheritdoc />
    public Task<IManagementResult<IReadOnlyList<SubscriptionDatacenterModel>>> ListSubscriptionDatacentersAsync(CancellationToken cancellationToken = default)
    {
        return SubscriptionApi.ListSubscriptionDatacentersInternalAsync(cancellationToken).ToManagementResultAsync();
    }

    /// <inheritdoc />
    public Task<IManagementResult<IReadOnlyList<SubscriptionUserModel>>> ListSubscriptionUsersAsync(CancellationToken cancellationToken = default)
        => PageEnumerator.CollectAsync<SubscriptionUserListingResponseServerModel, SubscriptionUserModel>(
            SubscriptionApi.ListSubscriptionUsersInternalAsync,
            page => page.Users,
            page => page.Pagination?.Token,
            cancellationToken);

    /// <inheritdoc />
    public Task<IManagementResult<SubscriptionUserModel>> GetSubscriptionUserAsync(UserIdentifier identifier, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(identifier);

        return SubscriptionApi.GetSubscriptionUserInternalAsync(identifier.ToUrlSegment(), cancellationToken).ToManagementResultAsync();
    }

    /// <inheritdoc />
    public Task<IManagementResult> ActivateSubscriptionUserAsync(UserIdentifier identifier, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(identifier);

        return SubscriptionApi.ActivateSubscriptionUserInternalAsync(identifier.ToUrlSegment(), cancellationToken).ToManagementResultAsync();
    }

    /// <inheritdoc />
    public Task<IManagementResult> DeactivateSubscriptionUserAsync(UserIdentifier identifier, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(identifier);

        return SubscriptionApi.DeactivateSubscriptionUserInternalAsync(identifier.ToUrlSegment(), cancellationToken).ToManagementResultAsync();
    }
}
