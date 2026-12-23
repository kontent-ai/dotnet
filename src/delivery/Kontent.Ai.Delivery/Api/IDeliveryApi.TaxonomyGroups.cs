using Kontent.Ai.Delivery.Api.Filtering;
using Kontent.Ai.Delivery.Handlers;
using Kontent.Ai.Delivery.TaxonomyGroups;

namespace Kontent.Ai.Delivery.Api;

/// <inheritdoc cref="IDeliveryApi"/>
internal partial interface IDeliveryApi
{
    /// <summary>
    /// Gets a single taxonomy group by its codename.
    /// </summary>
    /// <param name="codename">The codename of the taxonomy group.</param>
    /// <param name="waitForLoadingNewContent">Wait for loading new content header.</param>
    /// <param name="cachedOptions">Options captured for a cache fill.</param>
    /// <param name="cancellationToken">Cancellation token to cancel the request.</param>
    /// <returns>Raw JSON response containing the taxonomy group.</returns>
    [Get("/taxonomies/{codename}")]
    internal Task<IApiResponse<TaxonomyGroup>> GetTaxonomyInternalAsync(
        string codename,
        [Header(HttpRequestHeadersExtensions.WaitForLoadingNewContentHeaderName)] bool? waitForLoadingNewContent = null,
        [Property(DeliveryAuthenticationHandler.CachedOptionsName)] DeliveryOptions? cachedOptions = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets multiple taxonomy groups with optional filtering.
    /// </summary>
    /// <param name="queryParameters">Query parameters as a dictionary.</param>
    /// <param name="filters">Filters in the order they are sent.</param>
    /// <param name="waitForLoadingNewContent">Wait for loading new content header.</param>
    /// <param name="cachedOptions">Options captured for a cache fill.</param>
    /// <param name="cancellationToken">Cancellation token to cancel the request.</param>
    /// <returns>Raw JSON response containing the taxonomy groups.</returns>
    [Get("/taxonomies")]
    internal Task<IApiResponse<DeliveryTaxonomyListingResponse>> GetTaxonomiesInternalAsync(
        [Query] ListTaxonomyGroupsParams? queryParameters = null,
        [QueryConverter(typeof(FilterQueryConverter))] IReadOnlyList<KeyValuePair<string, string>>? filters = null,
        [Header(HttpRequestHeadersExtensions.WaitForLoadingNewContentHeaderName)] bool? waitForLoadingNewContent = null,
        [Property(DeliveryAuthenticationHandler.CachedOptionsName)] DeliveryOptions? cachedOptions = null,
        CancellationToken cancellationToken = default);
}
