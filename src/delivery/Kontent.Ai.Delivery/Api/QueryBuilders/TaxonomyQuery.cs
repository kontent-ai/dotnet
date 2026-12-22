using Kontent.Ai.Delivery.Api.QueryBuilders.Helpers;
using Kontent.Ai.Delivery.Caching;
using Kontent.Ai.Delivery.TaxonomyGroups;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Api.QueryBuilders;

/// <inheritdoc cref="ITaxonomyQuery"/>
internal sealed class TaxonomyQuery(
    IDeliveryApi api,
    string codename,
    QueryCache? cache,
    ILogger? logger = null) : ITaxonomyQuery, ICacheExpirationConfigurable
{
    private readonly QueryExecutor _executor = new("Taxonomy", codename, logger, cache);
    private bool _waitForLoadingNewContent;
    public TimeSpan? CacheExpiration { get; set; }

    public ITaxonomyQuery WaitForLoadingNewContent(bool enabled = true)
    {
        _waitForLoadingNewContent = enabled;
        return this;
    }

    public async Task<IDeliveryResult<ITaxonomyGroup>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var policy = new QueryPolicy(_waitForLoadingNewContent, CacheExpiration);

        return await _executor.ExecuteCachedAsync(
            policy,
            () => CacheKeyBuilder.BuildTaxonomyKey(codename),
            async (options, token) =>
            {
                var response = await api.GetTaxonomyInternalAsync(codename, policy.WaitHeader, options, token).ConfigureAwait(false);
                var result = await response.ToDeliveryResultAsync(logger).ConfigureAwait(false);
                return result.WithDependencies(DependenciesOf);
            },
            cancellationToken).ConfigureAwait(false);
    }

    private static string[] DependenciesOf(TaxonomyGroup value)
        => string.IsNullOrWhiteSpace(value.System.Codename) ? [] : [DeliveryCacheDependencies.ForTaxonomy(value.System.Codename)];
}
