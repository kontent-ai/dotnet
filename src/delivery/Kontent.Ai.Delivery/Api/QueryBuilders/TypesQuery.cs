using Kontent.Ai.Delivery.Api.Filtering;
using Kontent.Ai.Delivery.Api.QueryBuilders.Helpers;
using Kontent.Ai.Delivery.Caching;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Api.QueryBuilders;

/// <inheritdoc cref="ITypesQuery"/>
internal sealed class TypesQuery(
    IDeliveryApi api,
    QueryCache? cache,
    ILogger? logger = null) : ITypesQuery, ICacheExpirationConfigurable
{
    private readonly QueryExecutor _executor = new("Types", "list", logger, cache);
    private readonly SerializedFilterCollection _serializedFilters = [];
    private ListTypesParams _params = new();
    private bool _waitForLoadingNewContent;
    public TimeSpan? CacheExpiration { get; set; }

    public ITypesQuery WithElements(params string[] elementCodenames)
    {
        _params = _params with { Elements = string.Join(",", elementCodenames) };
        return this;
    }

    public ITypesQuery Skip(int skip)
    {
        _params = _params with { Skip = skip };
        return this;
    }

    public ITypesQuery Limit(int limit)
    {
        _params = _params with { Limit = limit };
        return this;
    }

    public ITypesQuery Where(Func<ITypesFilterBuilder, ITypesFilterBuilder> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        build(new TypesFilterBuilder(_serializedFilters));
        return this;
    }

    public ITypesQuery WaitForLoadingNewContent(bool enabled = true)
    {
        _waitForLoadingNewContent = enabled;
        return this;
    }

    public Task<IDeliveryResult<IDeliveryTypeListingResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
        => ExecuteAsync(_params, _serializedFilters.ToArray(), new QueryPolicy(_waitForLoadingNewContent, CacheExpiration), cancellationToken);

    private async Task<IDeliveryResult<IDeliveryTypeListingResponse>> ExecuteAsync(
        ListTypesParams parameters,
        IReadOnlyList<KeyValuePair<string, string>> filters,
        QueryPolicy policy,
        CancellationToken cancellationToken)
    {
        var result = await _executor.ExecuteCachedAsync(
            policy,
            () => CacheKeyBuilder.BuildTypesKey(parameters, filters),
            async (options, token) =>
            {
                var response = await api.GetTypesInternalAsync(
                    parameters, FilterQueryString.Render(filters), policy.WaitHeader, options, token).ConfigureAwait(false);
                var fetched = await response.ToDeliveryResultAsync(logger).ConfigureAwait(false);
                return fetched.WithDependencies(static page =>
                [
                    DeliveryCacheDependencies.TypesListScope,
                    .. page.Types
                        .Select(item => item.System.Codename)
                        .Where(codename => !string.IsNullOrWhiteSpace(codename))
                        .Select(DeliveryCacheDependencies.ForType),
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
