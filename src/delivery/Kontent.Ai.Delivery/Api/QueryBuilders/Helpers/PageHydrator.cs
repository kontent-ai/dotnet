namespace Kontent.Ai.Delivery.Api.QueryBuilders.Helpers;

/// <summary>
/// Turns a fetched page into the page a query returns. <paramref name="nextPage"/> runs the same query for the page
/// that follows and is null on the last one.
/// </summary>
internal delegate ValueTask<TPage> PageHydrator<in TFetched, TPage>(
    TFetched page,
    Func<CancellationToken, Task<IDeliveryResult<TPage>>>? nextPage,
    CancellationToken cancellationToken);
