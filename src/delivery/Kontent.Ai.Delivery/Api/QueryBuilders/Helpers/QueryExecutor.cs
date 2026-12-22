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
internal sealed record RawForm<TFetched, TValue>(
    Func<TFetched, CachedRawItemsPayload> Store,
    Func<CachedRawItemsPayload, CancellationToken, Task<TValue>> Restore);

/// <summary>Runs one query: logs it, and reads it through the cache when the query allows that.</summary>
internal sealed class QueryExecutor(string queryType, string identifier, ILogger? logger, QueryCache? cache = null)
{
    private readonly QueryLoggingHelper _log = new(logger, queryType, identifier);

    internal async Task<IDeliveryResult<T>> ExecuteAsync<T>(
        Func<CancellationToken, Task<IDeliveryResult<T>>> run,
        CancellationToken cancellationToken)
    {
        _log.LogQueryStarting();
        var stopwatch = _log.StartTimingIfEnabled();

        var result = await run(cancellationToken).ConfigureAwait(false);

        if (!result.IsSuccess)
            _log.LogQueryFailed(result.StatusCode, result.Error?.Message);

        _log.LogQueryCompleted(stopwatch, result.StatusCode, result.IsCacheHit, result.HasStaleContent);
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
                ? ReadThroughAsync(cacheKey(), policy, ct => fetch(options, ct), Itself, Itself, static (value, _) => Task.FromResult(value), token)
                : fetch(null, token),
            cancellationToken);

    /// <summary>For items, whose stored form and key depend on the manager's storage mode.</summary>
    internal Task<IDeliveryResult<TValue>> ExecuteCachedAsync<TFetched, TValue>(
        QueryPolicy policy,
        Func<CacheStorageMode, string> cacheKey,
        Func<DeliveryOptions?, CancellationToken, Task<IDeliveryResult<TFetched>>> fetch,
        Func<TFetched, TValue> select,
        RawForm<TFetched, TValue> raw,
        CancellationToken cancellationToken)
        where TFetched : class
        where TValue : class
        => ExecuteAsync(
            async token =>
            {
                if (CacheFor(policy) is not { } options)
                    return (await fetch(null, token).ConfigureAwait(false)).Map(select);

                var mode = cache!.Manager.StorageMode;
                var read = mode is CacheStorageMode.RawJson
                    ? ReadThroughAsync(cacheKey(mode), policy, ct => fetch(options, ct), raw.Store, select, raw.Restore, token)
                    : ReadThroughAsync(cacheKey(mode), policy, ct => fetch(options, ct), select, select, static (value, _) => Task.FromResult(value), token);
                return await read.ConfigureAwait(false);
            },
            cancellationToken);

    private DeliveryOptions? CacheFor(QueryPolicy policy) => policy.WaitForLoadingNewContent ? null : cache?.GetCacheableOptions();

    private static T Itself<T>(T value) => value;

    private async Task<IDeliveryResult<TValue>> ReadThroughAsync<TFetched, TStored, TValue>(
        string cacheKey,
        QueryPolicy policy,
        Func<CancellationToken, Task<IDeliveryResult<TFetched>>> fetch,
        Func<TFetched, TStored> store,
        Func<TFetched, TValue> select,
        Func<TStored, CancellationToken, Task<TValue>> restore,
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
                cacheKey,
                async token =>
                {
                    var result = fetched = await fetch(token).ConfigureAwait(false);
                    if (result.IsSuccess)
                        return new CacheEntry<TStored>(store(result.Value), result.DependencyKeys ?? []);

                    // An outage is thrown, so a manager with fail-safe can serve a stale copy. Any other failure is
                    // the origin's answer: nothing to cache, and no stale copy either, or an unpublished item would
                    // be served for as long as fail-safe allows.
                    return result.StatusCode == default || HttpRetryPredicates.IsRetryableStatusCode(result.StatusCode)
                        ? throw new OriginUnavailableException(result)
                        : null;
                },
                policy.CacheExpiration,
                cancellationToken).ConfigureAwait(false);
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

        var result = QueryExecutionResultHelper.EnsureApiResult(fetched, queryType, identifier).Map(select);
        return cached is null ? result : result.WithDependencies(_ => cached.DependencyKeys);
    }
}
