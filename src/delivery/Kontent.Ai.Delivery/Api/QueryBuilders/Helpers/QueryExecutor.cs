using System.Diagnostics;
using System.Net;
using Kontent.Ai.Common.Http;
using Kontent.Ai.Delivery.Caching;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Api.QueryBuilders.Helpers;

/// <summary>Per-query switches that decide whether and how long a result is cached.</summary>
internal readonly record struct QueryPolicy(bool WaitForLoadingNewContent, TimeSpan? CacheExpiration = null)
{
    internal bool? WaitHeader => WaitForLoadingNewContent ? true : null;
}

/// <summary>How a value is stored by a <see cref="CacheStorageMode.RawJson"/> manager.</summary>
internal sealed record RawCacheForm<TFetched, TValue>(
    Func<TFetched, CachedRawItemsPayload> Store,
    Func<CachedRawItemsPayload, CancellationToken, ValueTask<TValue>> Restore);

/// <summary>Runs one query: logs it, and reads it through the cache when the query allows that.</summary>
internal sealed class QueryExecutor(string queryType, string identifier, ILogger? logger, QueryCache? cache = null)
{
    private readonly QueryLoggingHelper _log = new(logger, queryType, identifier);

    internal async Task<IDeliveryResult<T>> ExecuteAsync<T>(
        Func<CancellationToken, Task<IDeliveryResult<T>>> run,
        CancellationToken cancellationToken)
    {
        _log.LogQueryStarting();
        var started = Stopwatch.GetTimestamp();

        var result = await run(cancellationToken).ConfigureAwait(false);

        if (result.IsSuccess)
            _log.LogQueryCompleted(started, result.StatusCode, result.IsCacheHit, result.HasStaleContent);
        else
            _log.LogQueryFailed(started, result.StatusCode, result.Error);

        return result;
    }

    internal Task<IDeliveryResult<T>> ExecuteCachedAsync<T>(
        QueryPolicy policy,
        Func<string> cacheKey,
        Func<DeliveryOptions?, CancellationToken, Task<IDeliveryResult<T>>> fetch,
        CancellationToken cancellationToken)
        where T : class
        => ExecuteAsync(
            token => CacheFor(policy) is { } options
                ? ReadHydratedAsync(cacheKey(), policy, ct => fetch(options, ct), token)
                : fetch(null, token),
            cancellationToken);

    /// <summary>
    /// For items, whose stored form and key depend on the manager's storage mode. Models that share a raw entry must not
    /// affect each other through it, so a raw fill stores the response whether or not this query's model can be hydrated.
    /// </summary>
    internal Task<IDeliveryResult<TValue>> ExecuteCachedAsync<TFetched, TValue>(
        QueryPolicy policy,
        Func<CacheStorageMode, string> cacheKey,
        Func<DeliveryOptions?, CancellationToken, Task<IDeliveryResult<TFetched>>> fetch,
        Func<TFetched, CancellationToken, ValueTask<TValue>> hydrate,
        RawCacheForm<TFetched, TValue> raw,
        CancellationToken cancellationToken)
        where TFetched : class
        where TValue : class
        => ExecuteAsync(
            async token =>
            {
                if (CacheFor(policy) is not { } options)
                    return await FetchHydratedAsync(null, token).ConfigureAwait(false);

                var mode = cache!.Manager.StorageMode;
                var key = cacheKey(mode);

                return mode is CacheStorageMode.RawJson
                    ? await ReadThroughAsync(key, policy, ct => fetch(options, ct), raw.Store, hydrate, raw.Restore, token).ConfigureAwait(false)
                    : await ReadHydratedAsync(key, policy, ct => FetchHydratedAsync(options, ct), token).ConfigureAwait(false);

                async Task<IDeliveryResult<TValue>> FetchHydratedAsync(DeliveryOptions? fillOptions, CancellationToken ct) =>
                    await (await fetch(fillOptions, ct).ConfigureAwait(false)).HydrateAsync(hydrate, ct).ConfigureAwait(false);
            },
            cancellationToken);

    private DeliveryOptions? CacheFor(QueryPolicy policy) => policy.WaitForLoadingNewContent ? null : cache?.GetCacheableOptions();

    // The stored value is the returned one, so a hit needs no conversion.
    private Task<IDeliveryResult<T>> ReadHydratedAsync<T>(
        string cacheKey,
        QueryPolicy policy,
        Func<CancellationToken, Task<IDeliveryResult<T>>> fetch,
        CancellationToken cancellationToken)
        where T : class
    {
        return ReadThroughAsync(cacheKey, policy, fetch, store: static value => value, hydrate: Unchanged, restore: Unchanged, cancellationToken);

        static ValueTask<T> Unchanged(T value, CancellationToken _) => ValueTask.FromResult(value);
    }

    private async Task<IDeliveryResult<TValue>> ReadThroughAsync<TFetched, TStored, TValue>(
        string cacheKey,
        QueryPolicy policy,
        Func<CancellationToken, Task<IDeliveryResult<TFetched>>> fetch,
        Func<TFetched, TStored> store,
        Func<TFetched, CancellationToken, ValueTask<TValue>> hydrate,
        Func<TStored, CancellationToken, ValueTask<TValue>> restore,
        CancellationToken cancellationToken)
        where TFetched : class
        where TStored : class
        where TValue : class
    {
        IDeliveryResult<TFetched>? fetched = null;
        CacheResult<TStored>? cached;

        try
        {
            cached = await cache!.Manager.GetOrSetAsync(
                cacheKey, FillAsync, policy.CacheExpiration, cancellationToken).ConfigureAwait(false);
        }
        catch (OriginUnavailableException unavailable)
        {
            return DeliveryResult.FailureFrom<TValue, object>(unavailable.Result);
        }

        // Only the manager knows which value it returned. An eager refresh runs the factory in the background, so
        // `fetched` may be set on a cache hit and says nothing about the value being served.
        if (cached is { FromFactory: false })
        {
            var hit = cached.IsStale
                ? DeliveryResult.FailSafeHit(cached.Value, cached.DependencyKeys)
                : DeliveryResult.CacheHit(cached.Value, cached.DependencyKeys);
            return await hit.HydrateAsync(restore, cancellationToken).ConfigureAwait(false);
        }

        return await (fetched ?? MissingApiResult<TFetched>())
            .HydrateAsync(hydrate, cancellationToken, cached?.DependencyKeys).ConfigureAwait(false);

        async Task<CacheEntry<TStored>?> FillAsync(CancellationToken token)
        {
            var result = await fetch(token).ConfigureAwait(false);
            fetched = result;
            if (result.IsSuccess)
                return new CacheEntry<TStored>(store(result.Value), result.DependencyKeys ?? []);

            // An outage is thrown, so a manager with fail-safe can serve a stale copy. Any other failure is the
            // origin's answer: null drops the stale copy too, or an unpublished item would keep being served.
            if (result.StatusCode == default || HttpRetryPredicates.IsRetryableStatusCode(result.StatusCode))
                throw new OriginUnavailableException(result);

            return null;
        }
    }

    // Status 0 is how the SDK reports a request that got no HTTP response; none was recorded here either.
    private IDeliveryResult<T> MissingApiResult<T>() => DeliveryResult.Failure<T>(
        string.Empty,
        default(HttpStatusCode),
        new Error
        {
            Message = $"No API response was recorded for '{queryType}' query '{identifier}' after a cache miss. " +
                "A custom IDeliveryCacheManager must invoke the factory on a miss, and set FromFactory only on the value that call produced.",
        });
}
