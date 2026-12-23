using Kontent.Ai.Subscription.Api;

namespace Kontent.Ai.Subscription.Http;

internal static class Listing
{
    internal static ListingPage<T> Page<T>(IReadOnlyList<T> items, PaginationResponse pagination) => new()
    {
        Items = items,
        ContinuationToken = NullIfEmpty(pagination.ContinuationToken),
    };

    internal static string? NullIfEmpty(string? continuationToken)
        => string.IsNullOrEmpty(continuationToken) ? null : continuationToken;

    /// <summary>
    /// Reads every page, one after another. A page that fails is the result of the whole listing.
    /// </summary>
    internal static async Task<SubscriptionResult<IReadOnlyList<T>>> ReadAllAsync<T>(
        Func<string?, CancellationToken, Task<SubscriptionResult<ListingPage<T>>>> readPage,
        CancellationToken cancellationToken)
    {
        var items = new List<T>();
        string? continuationToken = null;

        while (true)
        {
            var page = await readPage(continuationToken, cancellationToken).ConfigureAwait(false);
            if (!page.IsSuccess)
            {
                return SubscriptionResult<IReadOnlyList<T>>.Failure(page.Error, page.StatusCode, page.RequestUrl);
            }

            items.AddRange(page.Value.Items);
            continuationToken = page.Value.ContinuationToken;

            if (continuationToken is null)
            {
                return SubscriptionResult<IReadOnlyList<T>>.Success(items, page.StatusCode, page.RequestUrl);
            }
        }
    }
}
