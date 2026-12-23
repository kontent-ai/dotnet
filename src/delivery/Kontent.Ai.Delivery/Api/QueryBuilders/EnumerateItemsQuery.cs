using System.Diagnostics;
using Kontent.Ai.Delivery.Api.Filtering;
using Kontent.Ai.Delivery.Api.QueryBuilders.Helpers;
using Kontent.Ai.Delivery.ContentItems;
using Kontent.Ai.Delivery.ContentItems.Mapping;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Api.QueryBuilders;

/// <inheritdoc cref="IEnumerateItemsQuery{TModel}"/>
internal sealed class EnumerateItemsQuery<TModel>(
    IDeliveryApi api,
    ContentItemMapper contentItemMapper,
    ITypeProvider typeProvider,
    string? defaultRenditionPreset = null,
    Uri? customAssetDomain = null,
    ILogger? logger = null) : IEnumerateItemsQuery<TModel>
{
    private readonly QueryLoggingHelper _log = new(logger, "ItemsFeed", "feed");
    private EnumItemsParams _params = new();
    private bool _waitForLoadingNewContent;
    private readonly List<KeyValuePair<string, string>> _serializedFilters = [];
    private bool _typeFilterApplied;
    private KeyValuePair<string, string>? _languageFilter;
    private static bool IsDynamicModel => ModelTypeHelper.IsDynamic<TModel>();

    public IEnumerateItemsQuery<TModel> WithLanguage(string languageCodename, LanguageFallbackMode languageFallbackMode = LanguageFallbackMode.Enabled)
    {
        _params = _params with { Language = languageCodename };
        _languageFilter = SystemFilterHelpers.ReplaceSystemLanguageFilter(_serializedFilters, _languageFilter, languageCodename, languageFallbackMode);
        return this;
    }

    public IEnumerateItemsQuery<TModel> WithElements(params string[] elementCodenames)
    {
        _params = _params with { Elements = string.Join(",", elementCodenames) };
        return this;
    }

    public IEnumerateItemsQuery<TModel> WithoutElements(params string[] elementCodenames)
    {
        _params = _params with { ExcludeElements = string.Join(",", elementCodenames) };
        return this;
    }

    public IEnumerateItemsQuery<TModel> OrderBy(string elementOrAttributePath, OrderingMode orderingMode = OrderingMode.Ascending)
    {
        _params = _params with
        {
            OrderBy = orderingMode == OrderingMode.Ascending
                ? $"{elementOrAttributePath}[asc]"
                : $"{elementOrAttributePath}[desc]"
        };
        return this;
    }

    public IEnumerateItemsQuery<TModel> OrderByElement(string elementCodename, OrderingMode orderingMode = OrderingMode.Ascending)
        => OrderBy(FilterPath.Element(elementCodename), orderingMode);

    public IEnumerateItemsQuery<TModel> OrderBySystem(string propertyName, OrderingMode orderingMode = OrderingMode.Ascending)
        => OrderBy(FilterPath.System(propertyName), orderingMode);

    public IEnumerateItemsQuery<TModel> WaitForLoadingNewContent(bool enabled = true)
    {
        _waitForLoadingNewContent = enabled;
        return this;
    }

    public IEnumerateItemsQuery<TModel> Where(Func<IItemsFilterBuilder, IItemsFilterBuilder> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        var filterBuilder = new ItemsFilterBuilder(_serializedFilters);
        build(filterBuilder);
        return this;
    }

    private void ApplyGenericTypeFilter()
    {
        if (_typeFilterApplied)
            return;

        SystemFilterHelpers.AddGenericTypeFilter<TModel>(_serializedFilters, typeProvider, logger);
        _typeFilterApplied = true;
    }

    public Task<IDeliveryResult<IDeliveryItemsFeedResponse<TModel>>> ExecuteAsync(CancellationToken cancellationToken = default) =>
        ExecuteLoggedAsync(continuationToken: null, cancellationToken);

    public Task<IDeliveryResult<IDeliveryItemsFeedResponse<TModel>>> ExecuteAsync(string continuationToken, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(continuationToken);

        return ExecuteLoggedAsync(continuationToken, cancellationToken);
    }

    // Everything a feed request sends except the continuation token. A page's next-page fetcher replays the request
    // that produced the page, and a walk sends one request for all its pages, so a builder changed afterwards cannot
    // pair an old token with a different query.
    private sealed record FeedRequest(EnumItemsParams Parameters, IReadOnlyList<KeyValuePair<string, string>> Filters, bool? WaitForLoadingNewContent);

    // Throws for an unmapped model. That faults the task ExecuteLoggedAsync returns, and a walk's first MoveNextAsync.
    private FeedRequest CaptureRequest()
    {
        ApplyGenericTypeFilter();
        return new(_params, _serializedFilters.ToArray(), _waitForLoadingNewContent ? true : null);
    }

    private async Task<IDeliveryResult<IDeliveryItemsFeedResponse<TModel>>> ExecuteLoggedAsync(string? continuationToken, CancellationToken cancellationToken) =>
        await ExecuteLoggedAsync(CaptureRequest(), continuationToken, cancellationToken).ConfigureAwait(false);

    // Wraps one request in the same starting/completed bracket every other query builder emits. A walk goes straight
    // to ExecutePageAsync instead: it has its own Pagination bracket, and per-page timings would drown it.
    private async Task<IDeliveryResult<IDeliveryItemsFeedResponse<TModel>>> ExecuteLoggedAsync(
        FeedRequest request,
        string? continuationToken,
        CancellationToken cancellationToken)
    {
        _log.LogQueryStarting();
        var started = Stopwatch.GetTimestamp();

        var result = await ExecutePageAsync(request, continuationToken, cancellationToken).ConfigureAwait(false);

        // ExecutePageAsync has already logged a failure.
        if (result.IsSuccess)
            _log.LogQueryCompleted(started, result.StatusCode, result.IsCacheHit, result.HasStaleContent);

        return result;
    }

    // Internal, not private: the dynamic wrapper's walk needs this unlogged path too.
    internal Func<string?, CancellationToken, Task<IDeliveryResult<IDeliveryItemsFeedResponse<TModel>>>> StartWalk()
    {
        var request = CaptureRequest();
        return (continuationToken, cancellationToken) => ExecutePageAsync(request, continuationToken, cancellationToken);
    }

    private async Task<IDeliveryResult<IDeliveryItemsFeedResponse<TModel>>> ExecutePageAsync(
        FeedRequest request,
        string? continuationToken,
        CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        var (deliveryResult, nextContinuationToken) = await FetchFeedPageAsync(
            request,
            continuationToken,
            cancellationToken).ConfigureAwait(false);

        if (!deliveryResult.IsSuccess)
        {
            _log.LogQueryFailed(started, deliveryResult.StatusCode, deliveryResult.Error);
            return CreateFailureResult(deliveryResult);
        }

        var response = await PreparePageAsync(request, deliveryResult.Value, nextContinuationToken, cancellationToken).ConfigureAwait(false);
        return WrapSuccess(response, deliveryResult);
    }

    // The logged path: FetchNextPageAsync is one caller-issued request, exactly like ExecuteAsync(token), and gets
    // the same bracket. Only the walk skips it, because it brackets itself once with Pagination*.
    private Func<CancellationToken, Task<IDeliveryResult<IDeliveryItemsFeedResponse<TModel>>>>? CreateNextPageFetcher(
        FeedRequest request,
        string? continuationToken) =>
        string.IsNullOrEmpty(continuationToken) ? null : (ct => ExecuteLoggedAsync(request, continuationToken, ct));

    public DeliveryEnumeration<IContentItem<TModel>> EnumerateAsync(CancellationToken cancellationToken = default) =>
        LoggedDeliveryEnumeration.Create<IContentItem<TModel>, IDeliveryItemsFeedResponse<TModel>>(
            "ItemsFeed",
            logger,
            StartWalk,
            static response => new DeliveryPage<IContentItem<TModel>>
            {
                Items = response.Items,
                ContinuationToken = response.ContinuationToken,
            },
            cancellationToken);

    private async Task<(IDeliveryResult<DeliveryItemsFeedResponse<TModel>> DeliveryResult, string? ContinuationToken)> FetchFeedPageAsync(
        FeedRequest request,
        string? continuationToken,
        CancellationToken cancellationToken)
    {
        var resp = await api
            .GetItemsFeedInternalAsync<TModel>(
                request.Parameters,
                request.Filters,
                continuationToken,
                request.WaitForLoadingNewContent,
                cancellationToken)
            .ConfigureAwait(false);

        var deliveryResult = await resp.ToDeliveryResultAsync(logger).ConfigureAwait(false);
        return (deliveryResult, resp.Continuation());
    }

    private async Task<DeliveryItemsFeedResponse<TModel>> PreparePageAsync(
        FeedRequest request,
        DeliveryItemsFeedResponse<TModel> content,
        string? continuationToken,
        CancellationToken cancellationToken)
    {
        if (!IsDynamicModel)
        {
            foreach (var item in content.Items)
            {
                await contentItemMapper.CompleteItemAsync(
                        item,
                        content.ModularContent,
                        defaultRenditionPreset,
                        customAssetDomain,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        return content with
        {
            ContinuationToken = continuationToken,
            NextPageFetcher = CreateNextPageFetcher(request, continuationToken)
        };
    }

    private static IDeliveryResult<IDeliveryItemsFeedResponse<TModel>> WrapSuccess(
        DeliveryItemsFeedResponse<TModel> response,
        IDeliveryResult<DeliveryItemsFeedResponse<TModel>> apiResult) =>
        DeliveryResult.SuccessFrom<IDeliveryItemsFeedResponse<TModel>, DeliveryItemsFeedResponse<TModel>>(response, apiResult);

    private static IDeliveryResult<IDeliveryItemsFeedResponse<TModel>> CreateFailureResult(
        IDeliveryResult<DeliveryItemsFeedResponse<TModel>> deliveryResult) =>
        DeliveryResult.FailureFrom<IDeliveryItemsFeedResponse<TModel>, DeliveryItemsFeedResponse<TModel>>(deliveryResult);
}
