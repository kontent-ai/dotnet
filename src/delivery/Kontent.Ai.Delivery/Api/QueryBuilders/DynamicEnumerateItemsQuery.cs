using Kontent.Ai.Delivery.ContentItems;
using Kontent.Ai.Delivery.ContentItems.Mapping;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Api.QueryBuilders;

/// <inheritdoc cref="IDynamicEnumerateItemsQuery"/>
internal sealed class DynamicEnumerateItemsQuery(
    IDeliveryApi api,
    ContentItemMapper contentItemMapper,
    ITypeProvider typeProvider,
    string? defaultRenditionPreset = null,
    Uri? customAssetDomain = null,
    ILogger? logger = null) : IDynamicEnumerateItemsQuery
{
    private readonly EnumerateItemsQuery<IDynamicElements> _inner = new(
        api,
        contentItemMapper,
        typeProvider,
        defaultRenditionPreset,
        customAssetDomain,
        logger);

    public IDynamicEnumerateItemsQuery WithLanguage(string languageCodename, LanguageFallbackMode languageFallbackMode = LanguageFallbackMode.Enabled)
    {
        _inner.WithLanguage(languageCodename, languageFallbackMode);
        return this;
    }

    public IDynamicEnumerateItemsQuery WithElements(params string[] elementCodenames)
    {
        _inner.WithElements(elementCodenames);
        return this;
    }

    public IDynamicEnumerateItemsQuery WithoutElements(params string[] elementCodenames)
    {
        _inner.WithoutElements(elementCodenames);
        return this;
    }

    public IDynamicEnumerateItemsQuery OrderBy(string elementOrAttributePath, OrderingMode orderingMode = OrderingMode.Ascending)
    {
        _inner.OrderBy(elementOrAttributePath, orderingMode);
        return this;
    }

    public IDynamicEnumerateItemsQuery OrderByElement(string elementCodename, OrderingMode orderingMode = OrderingMode.Ascending)
    {
        _inner.OrderByElement(elementCodename, orderingMode);
        return this;
    }

    public IDynamicEnumerateItemsQuery OrderBySystem(string propertyName, OrderingMode orderingMode = OrderingMode.Ascending)
    {
        _inner.OrderBySystem(propertyName, orderingMode);
        return this;
    }

    public IDynamicEnumerateItemsQuery WaitForLoadingNewContent(bool enabled = true)
    {
        _inner.WaitForLoadingNewContent(enabled);
        return this;
    }

    public IDynamicEnumerateItemsQuery Where(Func<IItemsFilterBuilder, IItemsFilterBuilder> build)
    {
        _inner.Where(build);
        return this;
    }

    public Task<IDeliveryResult<IDeliveryItemsFeedResponse>> ExecuteAsync(CancellationToken cancellationToken = default) =>
        _inner.ExecuteAsync<IDeliveryItemsFeedResponse>(continuationToken: null, ConvertPageAsync, cancellationToken);

    public Task<IDeliveryResult<IDeliveryItemsFeedResponse>> ExecuteAsync(string continuationToken, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(continuationToken);

        return _inner.ExecuteAsync<IDeliveryItemsFeedResponse>(continuationToken, ConvertPageAsync, cancellationToken);
    }

    private async ValueTask<IDeliveryItemsFeedResponse> ConvertPageAsync(
        DeliveryItemsFeedResponse<IDynamicElements> page,
        Func<CancellationToken, Task<IDeliveryResult<IDeliveryItemsFeedResponse>>>? nextPage,
        CancellationToken cancellationToken)
    {
        var runtimeTypedItems = await contentItemMapper.RuntimeTypeItemsAsync(
            page.Items,
            page.ModularContent,
            defaultRenditionPreset,
            customAssetDomain,
            cancellationToken).ConfigureAwait(false);

        return new DynamicDeliveryItemsFeedResponse
        {
            Items = runtimeTypedItems,
            ModularContent = page.ModularContent,
            ContinuationToken = page.ContinuationToken,
            NextPageFetcher = nextPage
        };
    }

    public DeliveryEnumeration<IContentItem> EnumerateAsync(CancellationToken cancellationToken = default) =>
        LoggedDeliveryEnumeration.Create<IContentItem, IDeliveryItemsFeedResponse>(
            "ItemsFeed",
            logger,
            () => _inner.StartWalk<IDeliveryItemsFeedResponse>(ConvertPageAsync),
            static response => new DeliveryPage<IContentItem>
            {
                Items = response.Items,
                ContinuationToken = response.ContinuationToken,
            },
            cancellationToken);
}
