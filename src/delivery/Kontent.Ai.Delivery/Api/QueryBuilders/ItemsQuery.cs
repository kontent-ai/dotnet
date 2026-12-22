using Kontent.Ai.Delivery.Api.Filtering;
using Kontent.Ai.Delivery.Api.QueryBuilders.Helpers;
using Kontent.Ai.Delivery.Caching;
using Kontent.Ai.Delivery.ContentItems;
using Kontent.Ai.Delivery.ContentItems.Mapping;
using Kontent.Ai.Delivery.ContentItems.Processing;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Api.QueryBuilders;

/// <inheritdoc cref="IItemsQuery{TModel}"/>
internal sealed class ItemsQuery<TModel>(
    IDeliveryApi api,
    ContentItemMapper contentItemMapper,
    ContentDeserializer contentDeserializer,
    ITypeProvider typeProvider,
    QueryCache? cache,
    string? defaultRenditionPreset = null,
    Uri? customAssetDomain = null,
    ILogger? logger = null) : IItemsQuery<TModel>, ICacheExpirationConfigurable
{
    private readonly QueryExecutor _executor = new("Items", "list", logger, cache);
    private readonly SerializedFilterCollection _serializedFilters = [];
    private ListItemsParams _params = new();
    private bool _waitForLoadingNewContent;
    private bool _typeFilterApplied;
    private KeyValuePair<string, string>? _languageFilter;
    public TimeSpan? CacheExpiration { get; set; }
    private static bool IsDynamicModel => ModelTypeHelper.IsDynamic<TModel>();

    public IItemsQuery<TModel> WithLanguage(string languageCodename, LanguageFallbackMode languageFallbackMode = LanguageFallbackMode.Enabled)
    {
        _params = _params with { Language = languageCodename };
        _languageFilter = SystemFilterHelpers.ReplaceSystemLanguageFilter(_serializedFilters, _languageFilter, languageCodename, languageFallbackMode);
        return this;
    }

    public IItemsQuery<TModel> WithElements(params string[] elementCodenames)
    {
        _params = _params with { Elements = string.Join(",", elementCodenames) };
        return this;
    }

    public IItemsQuery<TModel> WithoutElements(params string[] elementCodenames)
    {
        _params = _params with { ExcludeElements = string.Join(",", elementCodenames) };
        return this;
    }

    public IItemsQuery<TModel> Depth(int depth)
    {
        _params = _params with { Depth = depth };
        return this;
    }

    public IItemsQuery<TModel> Skip(int skip)
    {
        _params = _params with { Skip = skip };
        return this;
    }

    public IItemsQuery<TModel> Limit(int limit)
    {
        _params = _params with { Limit = limit };
        return this;
    }

    public IItemsQuery<TModel> OrderBy(string elementOrAttributePath, OrderingMode orderingMode = OrderingMode.Ascending)
    {
        _params = _params with
        {
            OrderBy = orderingMode == OrderingMode.Ascending
                ? $"{elementOrAttributePath}[asc]"
                : $"{elementOrAttributePath}[desc]"
        };
        return this;
    }

    public IItemsQuery<TModel> OrderByElement(string elementCodename, OrderingMode orderingMode = OrderingMode.Ascending)
        => OrderBy(FilterPath.Element(elementCodename), orderingMode);

    public IItemsQuery<TModel> OrderBySystem(string propertyName, OrderingMode orderingMode = OrderingMode.Ascending)
        => OrderBy(FilterPath.System(propertyName), orderingMode);

    public IItemsQuery<TModel> WithTotalCount()
    {
        _params = _params with { IncludeTotalCount = true };
        return this;
    }

    public IItemsQuery<TModel> WaitForLoadingNewContent(bool enabled = true)
    {
        _waitForLoadingNewContent = enabled;
        return this;
    }

    public IItemsQuery<TModel> Where(Func<IItemsFilterBuilder, IItemsFilterBuilder> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        build(new ItemsFilterBuilder(_serializedFilters));
        return this;
    }

    public async Task<IDeliveryResult<IDeliveryItemListingResponse<TModel>>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        ApplyGenericTypeFilter();

        return await ExecuteAsync(
            _params,
            _serializedFilters.ToArray(),
            new QueryPolicy(_waitForLoadingNewContent, CacheExpiration),
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<IDeliveryResult<IDeliveryItemListingResponse<TModel>>> ExecuteAsync(
        ListItemsParams parameters,
        IReadOnlyList<KeyValuePair<string, string>> filters,
        QueryPolicy policy,
        CancellationToken cancellationToken)
    {
        var result = await _executor.ExecuteCachedAsync<DeliveryItemListingResponse<TModel>, DeliveryItemListingResponse<TModel>>(
            policy,
            mode => CacheKeyBuilder.BuildItemsKey(parameters, filters, mode is CacheStorageMode.RawJson ? null : typeof(TModel)),
            (options, token) => FetchAsync(parameters, filters, policy, options, token),
            static page => page,
            new(
                CachedRawItemsPayload.FromListing,
                (payload, token) => new(CachePayloadHelper.RehydrateListingAsync<TModel>(
                    payload, contentDeserializer, contentItemMapper, IsDynamicModel, defaultRenditionPreset, customAssetDomain, logger, token))),
            cancellationToken).ConfigureAwait(false);

        if (!result.IsSuccess || !result.Value.HasNextPage)
            return result;

        var nextSkip = OffsetPaginationHelper.GetNextSkip(result.Value.Pagination);
        return result.Map(page => page with
        {
            NextPageFetcher = token => ExecuteAsync(parameters with { Skip = nextSkip }, filters, policy, token),
        });
    }

    private async Task<IDeliveryResult<DeliveryItemListingResponse<TModel>>> FetchAsync(
        ListItemsParams parameters,
        IReadOnlyList<KeyValuePair<string, string>> filters,
        QueryPolicy policy,
        DeliveryOptions? options,
        CancellationToken cancellationToken)
    {
        var response = await api.GetItemsInternalAsync<TModel>(
            parameters, FilterQueryString.Render(filters), policy.WaitHeader, options, cancellationToken).ConfigureAwait(false);
        var result = await response.ToDeliveryResultAsync(logger).ConfigureAwait(false);

        if (result.IsSuccess && !IsDynamicModel)
        {
            foreach (var item in result.Value.Items)
            {
                await contentItemMapper.CompleteItemAsync(
                    item, result.Value.ModularContent, defaultRenditionPreset, customAssetDomain, cancellationToken).ConfigureAwait(false);
            }
        }

        return result.WithDependencies(static page =>
            [.. ResponseDependencyExtractor.Extract(page.Items, page.ModularContent), DeliveryCacheDependencies.ItemsListScope]);
    }

    private void ApplyGenericTypeFilter()
    {
        if (_typeFilterApplied)
            return;

        SystemFilterHelpers.AddGenericTypeFilter<TModel>(_serializedFilters, typeProvider, logger);
        _typeFilterApplied = true;
    }
}
