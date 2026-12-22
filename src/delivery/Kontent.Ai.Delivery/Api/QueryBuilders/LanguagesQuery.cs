using Kontent.Ai.Delivery.Api.Filtering;
using Kontent.Ai.Delivery.Api.QueryBuilders.Helpers;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Api.QueryBuilders;

/// <inheritdoc cref="ILanguagesQuery"/>
internal sealed class LanguagesQuery(
    IDeliveryApi api,
    ILogger? logger = null) : ILanguagesQuery
{
    private readonly QueryExecutor _executor = new("Languages", "list", logger);
    private LanguagesParams _params = new();
    private bool _waitForLoadingNewContent;

    public ILanguagesQuery OrderBy(string elementOrAttributePath, OrderingMode orderingMode = OrderingMode.Ascending)
    {
        _params = _params with
        {
            OrderBy = orderingMode == OrderingMode.Ascending
                ? $"{elementOrAttributePath}[asc]"
                : $"{elementOrAttributePath}[desc]"
        };
        return this;
    }

    public ILanguagesQuery OrderBySystem(string propertyName, OrderingMode orderingMode = OrderingMode.Ascending)
        => OrderBy(FilterPath.System(propertyName), orderingMode);

    public ILanguagesQuery Skip(int skip)
    {
        _params = _params with { Skip = skip };
        return this;
    }

    public ILanguagesQuery Limit(int limit)
    {
        _params = _params with { Limit = limit };
        return this;
    }

    public ILanguagesQuery WaitForLoadingNewContent(bool enabled = true)
    {
        _waitForLoadingNewContent = enabled;
        return this;
    }

    public Task<IDeliveryResult<IDeliveryLanguageListingResponse>> ExecuteAsync(CancellationToken cancellationToken = default)
        => ExecuteAsync(_params, new QueryPolicy(_waitForLoadingNewContent), cancellationToken);

    private async Task<IDeliveryResult<IDeliveryLanguageListingResponse>> ExecuteAsync(
        LanguagesParams parameters,
        QueryPolicy policy,
        CancellationToken cancellationToken)
    {
        var result = await _executor.ExecuteAsync(
            async token =>
            {
                var response = await api.GetLanguagesInternalAsync(parameters, policy.WaitHeader, token).ConfigureAwait(false);
                return await response.ToDeliveryResultAsync(logger).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);

        if (!result.IsSuccess || !result.Value.HasNextPage)
            return result;

        var nextSkip = OffsetPaginationHelper.GetNextSkip(result.Value.Pagination);
        return result.Map(page => page with
        {
            NextPageFetcher = token => ExecuteAsync(parameters with { Skip = nextSkip }, policy, token),
        });
    }
}
