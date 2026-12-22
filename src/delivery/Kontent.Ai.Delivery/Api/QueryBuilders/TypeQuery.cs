using Kontent.Ai.Delivery.Api.QueryBuilders.Helpers;
using Kontent.Ai.Delivery.Caching;
using Kontent.Ai.Delivery.ContentTypes;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Api.QueryBuilders;

/// <inheritdoc cref="ITypeQuery"/>
internal sealed class TypeQuery(
    IDeliveryApi api,
    string codename,
    QueryCache? cache,
    ILogger? logger = null) : ITypeQuery, ICacheExpirationConfigurable
{
    private readonly QueryExecutor _executor = new("Type", codename, logger, cache);
    private SingleTypeParams _params = new();
    private bool _waitForLoadingNewContent;
    public TimeSpan? CacheExpiration { get; set; }

    public ITypeQuery WithElements(params string[] elementCodenames)
    {
        _params = _params with { Elements = string.Join(",", elementCodenames) };
        return this;
    }

    public ITypeQuery WaitForLoadingNewContent(bool enabled = true)
    {
        _waitForLoadingNewContent = enabled;
        return this;
    }

    public async Task<IDeliveryResult<IContentType>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var parameters = _params;
        var policy = new QueryPolicy(_waitForLoadingNewContent, CacheExpiration);

        return await _executor.ExecuteCachedAsync(
            policy,
            () => CacheKeyBuilder.BuildTypeKey(codename, parameters),
            async (options, token) =>
            {
                var response = await api.GetTypeInternalAsync(codename, parameters, policy.WaitHeader, options, token).ConfigureAwait(false);
                var result = await response.ToDeliveryResultAsync(logger).ConfigureAwait(false);
                return result.WithDependencies(DependenciesOf);
            },
            cancellationToken).ConfigureAwait(false);
    }

    private static string[] DependenciesOf(ContentType value)
        => string.IsNullOrWhiteSpace(value.System.Codename) ? [] : [DeliveryCacheDependencies.ForType(value.System.Codename)];
}
