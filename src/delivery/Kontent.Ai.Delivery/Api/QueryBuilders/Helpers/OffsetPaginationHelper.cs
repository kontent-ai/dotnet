namespace Kontent.Ai.Delivery.Api.QueryBuilders.Helpers;

internal static class OffsetPaginationHelper
{
    internal static int GetNextSkip(IPagination pagination)
    {
        ArgumentNullException.ThrowIfNull(pagination);
        return pagination.Skip + pagination.Count;
    }

    /// <summary>The next page's fetcher, or <c>null</c> on the last page.</summary>
    internal static Func<CancellationToken, Task<T>>? NextPage<T>(IPagination pagination, Func<int, CancellationToken, Task<T>> fetchFrom)
        => string.IsNullOrEmpty(pagination.NextPageUrl) ? null : ct => fetchFrom(GetNextSkip(pagination), ct);
}
