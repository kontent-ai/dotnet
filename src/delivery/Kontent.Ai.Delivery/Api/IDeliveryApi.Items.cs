using Kontent.Ai.Delivery.Api.Filtering;
using Kontent.Ai.Delivery.Handlers;
using Kontent.Ai.Delivery.ContentItems;

namespace Kontent.Ai.Delivery.Api;

/// <summary>
/// Refit interface for Kontent.ai Delivery API.
/// </summary>
internal partial interface IDeliveryApi
{
    /// <summary>
    /// Gets a single content item by its codename.
    /// </summary>
    /// <typeparam name="TModel">The model the items' elements are read into.</typeparam>
    /// <param name="codename">The codename of the content item.</param>
    /// <param name="queryParameters">Query parameters.</param>
    /// <param name="waitForLoadingNewContent">Wait for loading new content header.</param>
    /// <param name="cachedOptions">Options captured for a cache fill.</param>
    /// <param name="cancellationToken">Cancellation token to cancel the request.</param>
    [Get("/items/{codename}")]
    internal Task<IApiResponse<DeliveryItemResponse<TModel>>> GetItemInternalAsync<TModel>(
        string codename,
        [Query] SingleItemParams? queryParameters = null,
        [Header(HttpRequestHeadersExtensions.WaitForLoadingNewContentHeaderName)] bool? waitForLoadingNewContent = null,
        [Property(DeliveryAuthenticationHandler.CachedOptionsName)] DeliveryOptions? cachedOptions = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets multiple content items with optional filtering.
    /// </summary>
    /// <typeparam name="TModel">The model the items' elements are read into.</typeparam>
    /// <param name="queryParameters">Query parameters.</param>
    /// <param name="filters">Filters in the order they are sent.</param>
    /// <param name="waitForLoadingNewContent">Wait for loading new content header.</param>
    /// <param name="cachedOptions">Options captured for a cache fill.</param>
    /// <param name="cancellationToken">Cancellation token to cancel the request.</param>
    [Get("/items")]
    internal Task<IApiResponse<DeliveryItemListingResponse<TModel>>> GetItemsInternalAsync<TModel>(
        [Query] ListItemsParams? queryParameters = null,
        [QueryConverter(typeof(FilterQueryConverter))] IReadOnlyList<KeyValuePair<string, string>>? filters = null,
        [Header(HttpRequestHeadersExtensions.WaitForLoadingNewContentHeaderName)] bool? waitForLoadingNewContent = null,
        [Property(DeliveryAuthenticationHandler.CachedOptionsName)] DeliveryOptions? cachedOptions = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets content items feed for enumeration.
    /// </summary>
    /// <typeparam name="TModel">The model the items' elements are read into.</typeparam>
    /// <param name="queryParameters">Query parameters for feed enumeration.</param>
    /// <param name="filters">Filters in the order they are sent.</param>
    /// <param name="waitForLoadingNewContent">Wait for loading new content header.</param>
    /// <param name="continuation">Token of the page to fetch; none fetches the first.</param>
    /// <param name="cancellationToken">Cancellation token to cancel the request.</param>
    [Get("/items-feed")]
    internal Task<IApiResponse<DeliveryItemsFeedResponse<TModel>>> GetItemsFeedInternalAsync<TModel>(
        [Query] EnumItemsParams? queryParameters = null,
        [QueryConverter(typeof(FilterQueryConverter))] IReadOnlyList<KeyValuePair<string, string>>? filters = null,
        [Header("X-Continuation")] string? continuation = null,
        [Header(HttpRequestHeadersExtensions.WaitForLoadingNewContentHeaderName)] bool? waitForLoadingNewContent = null,
        CancellationToken cancellationToken = default);
}
