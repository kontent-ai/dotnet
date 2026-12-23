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
                ? ReadHydratedAsync(cacheKey(), policy, ct => fetch(options, ct), static value => value, token)
                : fetch(null, token),
            cancellationToken);

    /// <summary>For items, whose stored form and key depend on the manager's storage mode.</summary>
    internal Task<IDeliveryResult<TValue>> ExecuteCachedAsync<TFetched, TValue>(
        QueryPolicy policy,
        Func<CacheStorageMode, string> cacheKey,
        Func<DeliveryOptions?, CancellationToken, Task<IDeliveryResult<TFetched>>> fetch,
        Func<TFetched, TValue> select,
        RawCacheForm<TFetched, TValue> raw,
        CancellationToken cancellationToken)
        where TFetched : class
        where TValue : class
        => ExecuteAsync(
            async token =>
            {
                if (CacheFor(policy) is not { } options)
                    return (await fetch(null, token).ConfigureAwait(false)).Map(select);

                var mode = cache!.Manager.StorageMode;
                var key = cacheKey(mode);
                Task<IDeliveryResult<TFetched>> FetchAsync(CancellationToken ct) => fetch(options, ct);

                return mode is CacheStorageMode.RawJson
                    ? await ReadThroughAsync(key, policy, FetchAsync, raw.Store, select, raw.Restore, token).ConfigureAwait(false)
                    : await ReadHydratedAsync(key, policy, FetchAsync, select, token).ConfigureAwait(false);
            },
            cancellationToken);

    private DeliveryOptions? CacheFor(QueryPolicy policy) => policy.WaitForLoadingNewContent ? null : cache?.GetCacheableOptions();

    // The stored value is the returned one, so a hit needs no conversion.
    private Task<IDeliveryResult<TValue>> ReadHydratedAsync<TFetched, TValue>(
        string cacheKey,
        QueryPolicy policy,
        Func<CancellationToken, Task<IDeliveryResult<TFetched>>> fetch,
        Func<TFetched, TValue> select,
        CancellationToken cancellationToken)
        where TFetched : class
        where TValue : class
        => ReadThroughAsync(
            cacheKey, policy, fetch, store: select, select, restore: static (value, _) => ValueTask.FromResult(value), cancellationToken);

    private async Task<IDeliveryResult<TValue>> ReadThroughAsync<TFetched, TStored, TValue>(
        string cacheKey,
        QueryPolicy policy,
        Func<CancellationToken, Task<IDeliveryResult<TFetched>>> fetch,
        Func<TFetched, TStored> store,
        Func<TFetched, TValue> select,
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
            var value = await restore(cached.Value, cancellationToken).ConfigureAwait(false);
            return cached.IsStale
                ? DeliveryResult.FailSafeHit(value, cached.DependencyKeys)
                : DeliveryResult.CacheHit(value, cached.DependencyKeys);
        }

        return (fetched ?? MissingApiResult<TFetched>()).Map(select, cached?.DependencyKeys);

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
