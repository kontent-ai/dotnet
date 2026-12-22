using Kontent.Ai.Common;
using Kontent.Ai.Common.Clients;
using Kontent.Ai.Subscription.Api;
using Kontent.Ai.Subscription.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Kontent.Ai.Subscription;

/// <summary>
/// Executes requests against the Kontent.ai Subscription API.
/// </summary>
/// <remarks>
/// Dispose a client built with <c>Create</c>. Disposing one resolved from a container releases nothing, because
/// the container owns its transport.
/// </remarks>
public sealed class SubscriptionClient : ISubscriptionClient, IDisposable, IAsyncDisposable
{
    private readonly ISubscriptionApi _api;
    private readonly OwnedResources _ownedResources;

    internal SubscriptionClient(ISubscriptionApi api, IDisposable? ownedResources = null)
    {
        _api = api;
        _ownedResources = new OwnedResources(ownedResources);
    }

    /// <summary>
    /// Builds a client without a container of your own: the same registration as
    /// <c>services.AddSubscriptionClient(configure)</c>, run inside a private container the client owns.
    /// Use it as a singleton for the lifetime of your application, and dispose it to release the container.
    /// </summary>
    /// <param name="configure">Configures the client: its options, HTTP client and resilience.</param>
    /// <exception cref="Microsoft.Extensions.Options.OptionsValidationException">The options fail validation.</exception>
    public static SubscriptionClient Create(Action<ISubscriptionClientBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        return CreateOwned(services => services.AddSubscriptionClient(configure));
    }

    /// <summary>
    /// Builds a client without a container of your own, from a pre-built options instance.
    /// </summary>
    /// <param name="options">The options to copy.</param>
    /// <param name="configure">Configures the client further, after the options are copied.</param>
    /// <exception cref="Microsoft.Extensions.Options.OptionsValidationException">The options fail validation.</exception>
    public static SubscriptionClient Create(SubscriptionOptions options, Action<ISubscriptionClientBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        return CreateOwned(services => services.AddSubscriptionClient(options, configure));
    }

    private static SubscriptionClient CreateOwned(Action<IServiceCollection> register)
        => OwnedClients.Create(
            register,
            static provider => new SubscriptionClient(
                provider.GetRequiredKeyedService<ISubscriptionApi>(NamedClients.Default),
                ownedResources: provider));

    /// <inheritdoc />
    public Task<SubscriptionResult<IReadOnlyList<ProjectModel>>> ListProjectsAsync(CancellationToken cancellationToken = default)
        => Listing.ReadAllAsync(ListProjectsPageAsync, cancellationToken);

    /// <inheritdoc />
    public Task<SubscriptionResult<ListingPage<ProjectModel>>> ListProjectsPageAsync(string? continuationToken = null, CancellationToken cancellationToken = default)
        => _api.ListProjectsAsync(Listing.NullIfEmpty(continuationToken), cancellationToken)
            .ToResultAsync(static response => Listing.Page(response.Projects, response.Pagination));

    /// <inheritdoc />
    public Task<SubscriptionResult<ProjectModel>> GetProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
        => _api.GetProjectAsync(projectId, cancellationToken).ToResultAsync();

    /// <inheritdoc />
    public Task<SubscriptionResult<ProjectModel>> CreateProjectAsync(ProjectCreateModel project, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        return _api.CreateProjectAsync(project, cancellationToken).ToResultAsync();
    }

    /// <inheritdoc />
    public Task<SubscriptionResult<ProjectModel>> UpdateProjectAsync(Guid projectId, ProjectUpdateModel project, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        return _api.UpdateProjectAsync(projectId, project, cancellationToken).ToResultAsync();
    }

    /// <inheritdoc />
    public Task<SubscriptionResult> ArchiveProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
        => _api.ArchiveProjectAsync(projectId, cancellationToken).ToResultAsync();

    /// <inheritdoc />
    public Task<SubscriptionResult> RestoreProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
        => _api.RestoreProjectAsync(projectId, cancellationToken).ToResultAsync();

    /// <inheritdoc />
    public Task<SubscriptionResult> DeleteProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
        => _api.DeleteProjectAsync(projectId, cancellationToken).ToResultAsync();

    /// <inheritdoc />
    public Task<SubscriptionResult<IReadOnlyList<DatacenterModel>>> ListDatacentersAsync(CancellationToken cancellationToken = default)
        => _api.ListDatacentersAsync(cancellationToken).ToResultAsync();

    /// <inheritdoc />
    public Task<SubscriptionResult<IReadOnlyList<UserModel>>> ListUsersAsync(CancellationToken cancellationToken = default)
        => Listing.ReadAllAsync(ListUsersPageAsync, cancellationToken);

    /// <inheritdoc />
    public Task<SubscriptionResult<ListingPage<UserModel>>> ListUsersPageAsync(string? continuationToken = null, CancellationToken cancellationToken = default)
        => _api.ListUsersAsync(Listing.NullIfEmpty(continuationToken), cancellationToken)
            .ToResultAsync(static response => Listing.Page(response.Users, response.Pagination));

    /// <inheritdoc />
    public Task<SubscriptionResult<UserModel>> GetUserAsync(UserIdentifier user, CancellationToken cancellationToken = default)
        => Send(user, _api.GetUserByIdAsync, _api.GetUserByEmailAsync, cancellationToken).ToResultAsync();

    /// <inheritdoc />
    public Task<SubscriptionResult> ActivateUserAsync(UserIdentifier user, CancellationToken cancellationToken = default)
        => Send(user, _api.ActivateUserByIdAsync, _api.ActivateUserByEmailAsync, cancellationToken).ToResultAsync();

    /// <inheritdoc />
    public Task<SubscriptionResult> DeactivateUserAsync(UserIdentifier user, CancellationToken cancellationToken = default)
        => Send(user, _api.DeactivateUserByIdAsync, _api.DeactivateUserByEmailAsync, cancellationToken).ToResultAsync();

    /// <inheritdoc />
    public void Dispose() => _ownedResources.Dispose();

    /// <inheritdoc />
    public ValueTask DisposeAsync() => _ownedResources.DisposeAsync();

    private static Task<TResponse> Send<TResponse>(
        UserIdentifier user,
        Func<string, CancellationToken, Task<TResponse>> byId,
        Func<string, CancellationToken, Task<TResponse>> byEmail,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);
        return user.Id is { } id ? byId(id, cancellationToken) : byEmail(user.Email!, cancellationToken);
    }
}
