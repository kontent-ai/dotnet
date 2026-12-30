using Kontent.Ai.Delivery.ContentItems;
using Kontent.Ai.Delivery.ContentItems.Mapping;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Api.QueryBuilders;

/// <inheritdoc cref="IDynamicItemQuery"/>
/// <remarks>
/// This query performs runtime type resolution for dynamic items. Cache support is intentionally
/// omitted as the runtime-typed result type varies per item, making caching complex.
/// Use strongly-typed queries (<see cref="IItemQuery{TModel}"/>) for cacheable results.
/// </remarks>
internal sealed class DynamicItemQuery(
    IDeliveryApi api,
    string codename,
    ContentItemMapper contentItemMapper,
    string? defaultRenditionPreset,
    Uri? customAssetDomain,
    ILogger logger) : IDynamicItemQuery
{
    private readonly ItemQuery<IDynamicElements> _inner = new(
        api,
        codename,
        contentItemMapper,
        cache: null,
        defaultRenditionPreset,
        customAssetDomain,
        logger);

    public IDynamicItemQuery WithLanguage(string languageCodename)
    {
        _inner.WithLanguage(languageCodename);
        return this;
    }

    public IDynamicItemQuery WithElements(params string[] elementCodenames)
    {
        _inner.WithElements(elementCodenames);
        return this;
    }

    public IDynamicItemQuery WithoutElements(params string[] elementCodenames)
    {
        _inner.WithoutElements(elementCodenames);
        return this;
    }

    public IDynamicItemQuery Depth(int depth)
    {
        _inner.Depth(depth);
        return this;
    }

    public IDynamicItemQuery WaitForLoadingNewContent(bool enabled = true)
    {
        _inner.WaitForLoadingNewContent(enabled);
        return this;
    }

    public Task<IDeliveryResult<DeliveryItemResponse>> ExecuteAsync(CancellationToken cancellationToken = default) =>
        _inner.ExecuteUncachedAsync(RuntimeType, cancellationToken);

    private DeliveryItemResponse RuntimeType(RawItems raw, CancellationToken cancellationToken) => new()
    {
        Item = contentItemMapper.MapRuntimeTyped(raw, defaultRenditionPreset, customAssetDomain, cancellationToken)[0],
        ModularContent = raw.ModularContent,
    };
}
