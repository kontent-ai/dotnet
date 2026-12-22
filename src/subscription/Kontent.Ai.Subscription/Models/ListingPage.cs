namespace Kontent.Ai.Subscription.Models;

/// <summary>
/// One page of a listing.
/// </summary>
/// <typeparam name="T">The type of the items.</typeparam>
public sealed record ListingPage<T>
{
    /// <summary>The items on the page. An empty page is not necessarily the last one.</summary>
    public required IReadOnlyList<T> Items { get; init; }

    /// <summary>Requests the next page. <c>null</c> on the last page.</summary>
    public string? ContinuationToken { get; init; }
}
