using System.Runtime.CompilerServices;

namespace Kontent.Ai.Delivery.Abstractions;

/// <summary>
/// A multi-request enumeration over a Delivery API collection, viewable either as a stream of items or as a stream of
/// pages.
/// </summary>
/// <remarks>
/// Enumeration is a composed operation over many requests, so it does not return an <see cref="IDeliveryResult{T}"/>:
/// a failed request throws <see cref="DeliveryRequestException"/>. To receive request failures as results, use the
/// query's single-request <c>ExecuteAsync</c> instead. Configuration errors and cancellation can still throw.
/// <para>
/// To enumerate another token-paged source, supply its page sequence to the constructor.
/// </para>
/// </remarks>
/// <typeparam name="T">The type of the enumerated items.</typeparam>
public sealed class DeliveryEnumeration<T> : IAsyncEnumerable<T>
{
    private readonly Func<string?, CancellationToken, IAsyncEnumerable<DeliveryPage<T>>> _pages;
    private readonly CancellationToken _requestCancellationToken;

    /// <summary>
    /// Creates an enumeration over a page sequence.
    /// </summary>
    /// <param name="pages">
    /// Produces the pages for a given continuation token and cancellation token. Invoked once per enumeration, so the
    /// sequence it returns need not be re-enumerable.
    /// </param>
    /// <param name="cancellationToken">
    /// Token supplied by the caller when the enumeration was requested. It is combined with any token supplied later
    /// at enumeration time; either one firing cancels the walk.
    /// </param>
    public DeliveryEnumeration(
        Func<string?, CancellationToken, IAsyncEnumerable<DeliveryPage<T>>> pages,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pages);

        _pages = pages;
        _requestCancellationToken = cancellationToken;
    }

    /// <summary>
    /// Views the enumeration as a stream of pages, exposing each page's continuation token so a walk can be
    /// checkpointed and resumed. Each iteration is one HTTP request; a failed request throws.
    /// </summary>
    /// <param name="continuationToken">
    /// A token previously taken from <see cref="DeliveryPage{T}.ContinuationToken"/> to resume from, or <c>null</c> to
    /// start at the first page.
    /// </param>
    // An empty token means the same as none, matching what a finished walk hands back. None, not the captured token:
    // EnumeratePagesAsync combines the two itself.
    public IAsyncEnumerable<DeliveryPage<T>> AsPages(string? continuationToken = null) =>
        EnumeratePagesAsync(string.IsNullOrEmpty(continuationToken) ? null : continuationToken, CancellationToken.None);

    /// <inheritdoc />
    public async IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
    {
        await foreach (var page in AsPages().WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            foreach (var item in page.Items)
            {
                yield return item;
            }
        }
    }

    /// <summary>
    /// Creates an enumeration over a fixed set of pages, without any transport. Intended for tests and fakes; the
    /// continuation token passed to <see cref="AsPages"/> is ignored.
    /// </summary>
    /// <param name="pages">The pages to yield, in order.</param>
    public static DeliveryEnumeration<T> FromPages(IEnumerable<DeliveryPage<T>> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);

        return new DeliveryEnumeration<T>((_, cancellationToken) => YieldAsync(pages, cancellationToken));
    }

    /// <summary>
    /// Walks pages until the continuation token runs out, turning a failed request into a throw. The one place that
    /// logic lives, so no enumeration can drift on how a walk terminates or how a failure surfaces.
    /// </summary>
    /// <typeparam name="TResponse">The per-page response the fetch returns.</typeparam>
    /// <param name="continuationToken">Token to resume from, or <c>null</c> to start at the first page.</param>
    /// <param name="fetchPage">Fetches one page for a given token.</param>
    /// <param name="selectPage">Projects a fetched response onto the page shape.</param>
    /// <param name="cancellationToken">The effective token for the walk.</param>
    internal static async IAsyncEnumerable<DeliveryPage<T>> Walk<TResponse>(
        string? continuationToken,
        Func<string?, CancellationToken, Task<IDeliveryResult<TResponse>>> fetchPage,
        Func<TResponse, DeliveryPage<T>> selectPage,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // Local to this walk: two enumerations of one DeliveryEnumeration never share continuation state.
        var token = continuationToken;

        while (true)
        {
            var result = await fetchPage(token, cancellationToken).ConfigureAwait(false);

            if (!result.IsSuccess)
            {
                throw new DeliveryRequestException(
                    result.Error?.Message ?? $"The Delivery API request failed with status code {(int)result.StatusCode}.",
                    result.StatusCode,
                    result.Error,
                    result.RequestUrl);
            }

            var page = selectPage(result.Value);
            yield return page;

            if (page.ContinuationToken is null)
            {
                yield break;
            }

            token = page.ContinuationToken;
        }
    }

    private static async IAsyncEnumerable<DeliveryPage<T>> YieldAsync(
        IEnumerable<DeliveryPage<T>> pages,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.CompletedTask.ConfigureAwait(false);

        foreach (var page in pages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return page;
        }
    }

    // Linked by hand: passing both tokens to [EnumeratorCancellation] keeps the linked source on the shared enumerable,
    // so overlapping walks of one AsPages() result would dispose each other's.
    private async IAsyncEnumerable<DeliveryPage<T>> EnumeratePagesAsync(
        string? continuationToken,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(_requestCancellationToken, cancellationToken);

        await foreach (var page in _pages(continuationToken, linked.Token).ConfigureAwait(false))
        {
            yield return page;
        }
    }
}
