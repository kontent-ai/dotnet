using Kontent.Ai.Delivery.ContentItems;
using Kontent.Ai.Delivery.ContentItems.Mapping;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Api.QueryBuilders;

/// <summary>
/// Concrete implementation of <see cref="IDynamicItemsQuery"/> using the modernized Result pattern.
/// Supports runtime type resolution via <see cref="ContentItemMapper.TryRuntimeTypeItemAsync"/>.
/// </summary>
/// <remarks>
/// Cache support is intentionally omitted as the runtime-typed result type varies per item.
/// Use strongly-typed queries (<see cref="IItemsQuery{TModel}"/>) for cacheable results.
/// </remarks>
internal sealed class DynamicItemsQuery(
    IDeliveryApi api,
    ContentItemMapper contentItemMapper,
    ContentDeserializer contentDeserializer,
    ITypeProvider typeProvider,
    string? defaultRenditionPreset = null,
    Uri? customAssetDomain = null,
    ILogger? logger = null) : IDynamicItemsQuery
{
    private readonly ItemsQuery<IDynamicElements> _inner = new(
        api,
        contentItemMapper,
        contentDeserializer,
        typeProvider,
        cache: null,
        defaultRenditionPreset,
        customAssetDomain,
        logger);

    public IDynamicItemsQuery WithLanguage(string languageCodename, LanguageFallbackMode languageFallbackMode = LanguageFallbackMode.Enabled)
    {
        _inner.WithLanguage(languageCodename, languageFallbackMode);
        return this;
    }

    public IDynamicItemsQuery WithElements(params string[] elementCodenames)
    {
        _inner.WithElements(elementCodenames);
        return this;
    }

    public IDynamicItemsQuery WithoutElements(params string[] elementCodenames)
    {
        _inner.WithoutElements(elementCodenames);
        return this;
    }

    public IDynamicItemsQuery Depth(int depth)
    {
        _inner.Depth(depth);
        return this;
    }

    public IDynamicItemsQuery Skip(int skip)
    {
        _inner.Skip(skip);
        return this;
    }

    public IDynamicItemsQuery Limit(int limit)
    {
        _inner.Limit(limit);
        return this;
    }

    public IDynamicItemsQuery OrderBy(string elementOrAttributePath, OrderingMode orderingMode = OrderingMode.Ascending)
    {
        _inner.OrderBy(elementOrAttributePath, orderingMode);
        return this;
    }

    public IDynamicItemsQuery OrderByElement(string elementCodename, OrderingMode orderingMode = OrderingMode.Ascending)
    {
        _inner.OrderByElement(elementCodename, orderingMode);
        return this;
    }

    public IDynamicItemsQuery OrderBySystem(string propertyName, OrderingMode orderingMode = OrderingMode.Ascending)
    {
        _inner.OrderBySystem(propertyName, orderingMode);
        return this;
    }

    public IDynamicItemsQuery WithTotalCount()
    {
        _inner.WithTotalCount();
        return this;
    }

    public IDynamicItemsQuery WaitForLoadingNewContent(bool enabled = true)
    {
        _inner.WaitForLoadingNewContent(enabled);
        return this;
    }

    public IDynamicItemsQuery Where(Func<IItemsFilterBuilder, IItemsFilterBuilder> build)
    {
        _inner.Where(build);
        return this;
    }

    public Task<IDeliveryResult<IDeliveryItemListingResponse>> ExecuteAsync(CancellationToken cancellationToken = default) =>
        _inner.ExecuteUncachedAsync<IDeliveryItemListingResponse>(ConvertPageAsync, cancellationToken);

    private async ValueTask<IDeliveryItemListingResponse> ConvertPageAsync(
        DeliveryItemListingResponse<IDynamicElements> page,
        Func<CancellationToken, Task<IDeliveryResult<IDeliveryItemListingResponse>>>? nextPage,
        CancellationToken cancellationToken)
    {
        var runtimeTypedItems = await contentItemMapper.RuntimeTypeItemsAsync(
            page.Items,
            page.ModularContent,
            defaultRenditionPreset,
            customAssetDomain,
            cancellationToken).ConfigureAwait(false);

        return new DynamicDeliveryItemListingResponse
        {
            Items = runtimeTypedItems,
            Pagination = page.Pagination,
            ModularContent = page.ModularContent,
            NextPageFetcher = nextPage
        };
    }
}
