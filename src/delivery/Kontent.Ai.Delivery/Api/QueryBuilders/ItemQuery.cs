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
    ContentDeserializer contentDeserializer,
    QueryCache? cache,
    string? defaultRenditionPreset = null,
    Uri? customAssetDomain = null,
    ILogger? logger = null) : IItemQuery<TModel>, ICacheExpirationConfigurable
{
    private readonly QueryExecutor _executor = new("Item", codename, logger, cache);
    private SingleItemParams _params = new();
    private bool _waitForLoadingNewContent;
    public TimeSpan? CacheExpiration { get; set; }
    private static bool IsDynamicModel => ModelTypeHelper.IsDynamic<TModel>();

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

        return _executor.ExecuteCachedAsync<DeliveryItemResponse<TModel>, IContentItem<TModel>>(
            policy,
            mode => CacheKeyBuilder.BuildItemKey(codename, parameters, mode is CacheStorageMode.RawJson ? null : typeof(TModel)),
            (options, token) => FetchAsync(parameters, policy, options, token),
            Hydrate,
            new(
                static response => CachedRawItemsPayload.FromItem(response.Item, response.ModularContent),
                (payload, token) => CachePayloadHelper.RehydrateItem<TModel>(
                    payload, contentDeserializer, contentItemMapper, IsDynamicModel, defaultRenditionPreset, customAssetDomain, logger, token)),
            cancellationToken);
    }

    /// <summary>
    /// Uncached, with the modular content the typed result does not carry. For the dynamic query, which has no cache.
    /// </summary>
    internal Task<IDeliveryResult<TOut>> ExecuteUncachedAsync<TOut>(
        Func<DeliveryItemResponse<TModel>, CancellationToken, TOut> hydrate,
        CancellationToken cancellationToken)
        => _executor.ExecuteAsync(
            async token =>
            {
                var result = await FetchAsync(_params, new QueryPolicy(_waitForLoadingNewContent), null, token).ConfigureAwait(false);
                return result.Hydrate(hydrate, token);
            },
            cancellationToken);

    private async Task<IDeliveryResult<DeliveryItemResponse<TModel>>> FetchAsync(
        SingleItemParams parameters,
        QueryPolicy policy,
        DeliveryOptions? options,
        CancellationToken cancellationToken)
    {
        var response = await api.GetItemInternalAsync<TModel>(
            codename, parameters, policy.WaitHeader, options, cancellationToken).ConfigureAwait(false);
        var result = await response.ToDeliveryResultAsync(logger).ConfigureAwait(false);
        return result.WithDependencies(static r => ResponseDependencyExtractor.Extract([r.Item], r.ModularContent));
    }

    private IContentItem<TModel> Hydrate(DeliveryItemResponse<TModel> response, CancellationToken cancellationToken)
    {
        if (!IsDynamicModel)
        {
            contentItemMapper.CompleteItems(
                [response.Item], response.ModularContent, defaultRenditionPreset, customAssetDomain, cancellationToken);
        }

        return response.Item;
    }
}
