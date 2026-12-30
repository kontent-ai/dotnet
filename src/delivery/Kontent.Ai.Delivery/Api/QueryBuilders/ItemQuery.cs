using Kontent.Ai.Delivery.Api.QueryBuilders.Helpers;
using Kontent.Ai.Delivery.Caching;
using Kontent.Ai.Delivery.ContentItems;
using Kontent.Ai.Delivery.ContentItems.Mapping;
using Kontent.Ai.Delivery.ContentItems.Processing;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Api.QueryBuilders;

/// <inheritdoc cref="IItemQuery{TModel}"/>
internal sealed class ItemQuery<TModel>(
    IDeliveryApi api,
    string codename,
    ContentItemMapper contentItemMapper,
    QueryCache? cache,
    string? defaultRenditionPreset,
    Uri? customAssetDomain,
    ILogger logger) : IItemQuery<TModel>, ICacheExpirationConfigurable
{
    private readonly QueryExecutor _executor = new("Item", codename, logger, cache);
    private SingleItemParams _params = new();
    private bool _waitForLoadingNewContent;
    public TimeSpan? CacheExpiration { get; set; }

    public IItemQuery<TModel> WithLanguage(string languageCodename)
    {
        _params = _params with { Language = languageCodename };
        return this;
    }

    public IItemQuery<TModel> WithElements(params string[] elementCodenames)
    {
        _params = _params with { Elements = string.Join(",", elementCodenames) };
        return this;
    }

    public IItemQuery<TModel> WithoutElements(params string[] elementCodenames)
    {
        _params = _params with { ExcludeElements = string.Join(",", elementCodenames) };
        return this;
    }

    public IItemQuery<TModel> Depth(int depth)
    {
        _params = _params with { Depth = depth };
        return this;
    }

    public IItemQuery<TModel> WaitForLoadingNewContent(bool enabled = true)
    {
        _waitForLoadingNewContent = enabled;
        return this;
    }

    public Task<IDeliveryResult<IContentItem<TModel>>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var parameters = _params;
        var policy = new QueryPolicy(_waitForLoadingNewContent, CacheExpiration);

        return _executor.ExecuteItemsAsync(
            policy,
            mode => CacheKeyBuilder.BuildItemKey(codename, parameters, mode is CacheStorageMode.RawJson ? null : typeof(TModel)),
            (options, token) => FetchAsync(parameters, policy, options, token),
            Hydrate,
            new(typeof(TModel), contentItemMapper, defaultRenditionPreset, customAssetDomain),
            cancellationToken);
    }

    /// <summary>
    /// Uncached, with a conversion of its own. For the dynamic query, which has no cache.
    /// </summary>
    internal Task<IDeliveryResult<TOut>> ExecuteUncachedAsync<TOut>(
        Func<RawItems, CancellationToken, TOut> hydrate,
        CancellationToken cancellationToken)
        => _executor.ExecuteAsync(
            async token =>
            {
                var result = await FetchAsync(_params, new QueryPolicy(_waitForLoadingNewContent), null, token).ConfigureAwait(false);
                return result.Hydrate(hydrate, token);
            },
            cancellationToken);

    private async Task<IDeliveryResult<RawItems>> FetchAsync(
        SingleItemParams parameters,
        QueryPolicy policy,
        DeliveryOptions? options,
        CancellationToken cancellationToken)
    {
        var response = await api.GetItemInternalAsync(
            codename, parameters, policy.WaitHeader, options, cancellationToken).ConfigureAwait(false);
        return response.ToDeliveryResult(logger)
            .Map(static raw => new RawItems { Items = [raw.Item], ModularContent = raw.ModularContent })
            .WithDependencies(ResponseDependencyExtractor.Extract);
    }

    private IContentItem<TModel> Hydrate(RawItems raw, CancellationToken cancellationToken)
        => contentItemMapper.Map<TModel>(raw, defaultRenditionPreset, customAssetDomain, cancellationToken)[0];
}
