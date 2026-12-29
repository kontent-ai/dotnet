using System.Diagnostics;
using Kontent.Ai.Delivery.Api.Filtering;
using Kontent.Ai.Delivery.Api.QueryBuilders.Helpers;
using Kontent.Ai.Delivery.UsedIn;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Api.QueryBuilders;

/// <inheritdoc cref="IItemUsedInQuery"/>
internal sealed class ItemUsedInQuery(
    IDeliveryApi api,
    string codename,
    ILogger logger) : IItemUsedInQuery
{
    private readonly List<KeyValuePair<string, string>> _serializedFilters = [];
    private readonly UsedInQueryCore _core = new(
        "ItemUsedIn",
        codename,
        api.GetItemUsedInInternalAsync,
        logger);

    public IItemUsedInQuery WaitForLoadingNewContent(bool enabled = true)
    {
        _core.WaitForLoadingNewContent(enabled);
        return this;
    }

    public IItemUsedInQuery Where(Func<IItemsFilterBuilder, IItemsFilterBuilder> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var filterBuilder = new ItemsFilterBuilder(_serializedFilters);
        build(filterBuilder);
        return this;
    }

    public Task<IDeliveryResult<DeliveryPage<IUsedInItem>>> ExecuteAsync(CancellationToken cancellationToken = default)
        => _core.ExecuteLoggedAsync(_serializedFilters, continuationToken: null, cancellationToken);

    public Task<IDeliveryResult<DeliveryPage<IUsedInItem>>> ExecuteAsync(string continuationToken, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(continuationToken);

        return _core.ExecuteLoggedAsync(_serializedFilters, continuationToken, cancellationToken);
    }

    public DeliveryEnumeration<IUsedInItem> EnumerateAsync(CancellationToken cancellationToken = default)
        => _core.CreateEnumeration(_serializedFilters, cancellationToken);
}

/// <inheritdoc cref="IAssetUsedInQuery"/>
internal sealed class AssetUsedInQuery(
    IDeliveryApi api,
    string codename,
    ILogger logger) : IAssetUsedInQuery
{
    private readonly List<KeyValuePair<string, string>> _serializedFilters = [];
    private readonly UsedInQueryCore _core = new(
        "AssetUsedIn",
        codename,
        api.GetAssetUsedInInternalAsync,
        logger);

    public IAssetUsedInQuery WaitForLoadingNewContent(bool enabled = true)
    {
        _core.WaitForLoadingNewContent(enabled);
        return this;
    }

    public IAssetUsedInQuery Where(Func<IItemsFilterBuilder, IItemsFilterBuilder> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var filterBuilder = new ItemsFilterBuilder(_serializedFilters);
        build(filterBuilder);
        return this;
    }

    public Task<IDeliveryResult<DeliveryPage<IUsedInItem>>> ExecuteAsync(CancellationToken cancellationToken = default)
        => _core.ExecuteLoggedAsync(_serializedFilters, continuationToken: null, cancellationToken);

    public Task<IDeliveryResult<DeliveryPage<IUsedInItem>>> ExecuteAsync(string continuationToken, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(continuationToken);

        return _core.ExecuteLoggedAsync(_serializedFilters, continuationToken, cancellationToken);
    }

    public DeliveryEnumeration<IUsedInItem> EnumerateAsync(CancellationToken cancellationToken = default)
        => _core.CreateEnumeration(_serializedFilters, cancellationToken);
}


internal sealed class UsedInQueryCore(
    string queryType,
    string codename,
    Func<string, IReadOnlyList<KeyValuePair<string, string>>?, bool?, string?, CancellationToken, Task<IApiResponse<DeliveryUsedInResponse>>> fetchPage,
    ILogger logger)
{
    private readonly QueryLoggingHelper _log = new(logger, queryType, codename);
    private bool _waitForLoadingNewContent;

    public void WaitForLoadingNewContent(bool enabled = true) => _waitForLoadingNewContent = enabled;

    // Everything a used-in request sends except the continuation token. A walk captures one for all its pages.
    private sealed record UsedInRequest(IReadOnlyList<KeyValuePair<string, string>> Filters, bool? WaitForLoadingNewContent);

    private UsedInRequest CaptureRequest(List<KeyValuePair<string, string>> filters) =>
        new(filters.ToArray(), _waitForLoadingNewContent ? true : null);

    // Logs one request like every other query does. A walk goes straight to ExecutePageAsync instead, so it logs only a
    // failed page: a completed entry for every page would drown the rest.
    public async Task<IDeliveryResult<DeliveryPage<IUsedInItem>>> ExecuteLoggedAsync(
        List<KeyValuePair<string, string>> filters,
        string? continuationToken,
        CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();

        var result = await ExecutePageAsync(CaptureRequest(filters), continuationToken, cancellationToken).ConfigureAwait(false);

        // ExecutePageAsync has already logged a failure.
        if (result.IsSuccess)
            _log.LogQueryCompleted(started, result.StatusCode, result.IsCacheHit, result.HasStaleContent);

        return result;
    }

    public DeliveryEnumeration<IUsedInItem> CreateEnumeration(List<KeyValuePair<string, string>> filters, CancellationToken cancellationToken) =>
        new(
            (continuationToken, walkToken) =>
            {
                var request = CaptureRequest(filters);
                return DeliveryEnumeration<IUsedInItem>.Walk(
                    continuationToken, (token, ct) => ExecutePageAsync(request, token, ct), static page => page, walkToken);
            },
            cancellationToken);

    private async Task<IDeliveryResult<DeliveryPage<IUsedInItem>>> ExecutePageAsync(
        UsedInRequest request,
        string? continuationToken,
        CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var response = await fetchPage(
            codename,
            request.Filters,
            request.WaitForLoadingNewContent,
            continuationToken,
            cancellationToken).ConfigureAwait(false);

        var deliveryResult = response.ToDeliveryResult(logger);
        if (!deliveryResult.IsSuccess)
        {
            _log.LogQueryFailed(started, deliveryResult.StatusCode, deliveryResult.Error);
            return DeliveryResult.FailureFrom<DeliveryPage<IUsedInItem>, DeliveryUsedInResponse>(deliveryResult);
        }

        var page = new DeliveryPage<IUsedInItem>
        {
            Items = deliveryResult.Value.Items,
            ContinuationToken = response.Continuation(),
        };

        return DeliveryResult.SuccessFrom(page, deliveryResult);
    }
}
