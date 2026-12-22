using Kontent.Ai.Delivery.Api.Filtering;
using Kontent.Ai.Delivery.Api.QueryBuilders.Helpers;
using Kontent.Ai.Delivery.Caching;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Api.QueryBuilders;

/// <inheritdoc cref="ITaxonomiesQuery"/>
internal sealed class TaxonomiesQuery(
    IDeliveryApi api,
    QueryCache? cache,
    ILogger? logger = null) : ITaxonomiesQuery, ICacheExpirationConfigurable
{
    private readonly QueryExecutor _executor = new("Taxonomies", "list", logger, cache);
    private readonly SerializedFilterCollection _serializedFilters = [];
    private ListTaxonomyGroupsParams _params = new();
    private bool _waitForLoadingNewContent;
    public TimeSpan? CacheExpiration { get; set; }

    public ITaxonomiesQuery Skip(int skip)
    {
        _params = _params with { Skip = skip };
        return this;
    }

    public ITaxonomiesQuery Limit(int limit)
    {
        _params = _params with { Limit = limit };
        return this;
    }

    public ITaxonomiesQuery Where(Func<ITaxonomiesFilterBuilder, ITaxonomiesFilterBuilder> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        build(new TaxonomiesFilterBuilder(_serializedFilters));
        return this;
    }

    public ITaxonomiesQuery WaitForLoadingNewContent(bool enabled = true)
    {
        _waitForLoadingNewContent = enabled;
        return this;
    }

    public Task<IDeliveryResult<IDeliveryTaxonomyListingResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
        => ExecuteAsync(_params, _serializedFilters.ToArray(), new QueryPolicy(_waitForLoadingNewContent, CacheExpiration), cancellationToken);

    private async Task<IDeliveryResult<IDeliveryTaxonomyListingResponse>> ExecuteAsync(
        ListTaxonomyGroupsParams parameters,
        IReadOnlyList<KeyValuePair<string, string>> filters,
        QueryPolicy policy,
        CancellationToken cancellationToken)
    {
        var result = await _executor.ExecuteCachedAsync(
            policy,
            () => CacheKeyBuilder.BuildTaxonomiesKey(parameters, filters),
            async (options, token) =>
            {
                var response = await api.GetTaxonomiesInternalAsync(
                    parameters, FilterQueryString.Render(filters), policy.WaitHeader, options, token).ConfigureAwait(false);
                var fetched = await response.ToDeliveryResultAsync(logger).ConfigureAwait(false);
                return fetched.WithDependencies(static page =>
                [
                    DeliveryCacheDependencies.TaxonomiesListScope,
                    .. page.Taxonomies
                        .Select(item => item.System.Codename)
                        .Where(codename => !string.IsNullOrWhiteSpace(codename))
                        .Select(DeliveryCacheDependencies.ForTaxonomy),
                ]);
            },
            cancellationToken).ConfigureAwait(false);

        if (!result.IsSuccess || !result.Value.HasNextPage)
            return result;

        var nextSkip = OffsetPaginationHelper.GetNextSkip(result.Value.Pagination);
        return result.Map(page => page with
        {
            NextPageFetcher = token => ExecuteAsync(parameters with { Skip = nextSkip }, filters, policy, token),
        });
    }
}
