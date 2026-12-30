using System.Diagnostics;
using Kontent.Ai.Delivery.Abstractions;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Kontent.Ai.Delivery.Tests.Caching;

internal static class CacheManagerTestHelpers
{
    public static MemoryDistributedCache NewDistributedCache() => new(Options.Create(new MemoryDistributedCacheOptions()));

    public static Task PopulateCache(IDeliveryCacheManager manager, string key, TestCacheValue value, string[] dependencies, TimeSpan? expiration = null)
        => manager.GetOrSetAsync(key, _ =>
            Task.FromResult<CacheEntry<TestCacheValue>?>(new CacheEntry<TestCacheValue>(value, dependencies)),
            expiration);

    public static async Task<bool> IsFactoryCalledAsync(IDeliveryCacheManager manager, string key)
    {
        var factoryCalled = false;
        await manager.GetOrSetAsync<TestCacheValue>(key, _ =>
        {
            factoryCalled = true;
            return Task.FromResult<CacheEntry<TestCacheValue>?>(null);
        });
        return factoryCalled;
    }

    public static async Task<bool> WaitUntilAsync(Func<Task<bool>> condition, TimeSpan timeout, TimeSpan pollInterval)
    {
        var sw = Stopwatch.StartNew();
        using var timer = new PeriodicTimer(pollInterval);
        do
        {
            if (await condition())
                return true;
        }
        while (sw.Elapsed < timeout && await timer.WaitForNextTickAsync());

        return await condition();
    }
}

internal sealed class TestCacheValue
{
    public int Id { get; set; }
    public string? Name { get; set; }
    public string[]? Tags { get; set; }
    public TestCacheValue? Nested { get; set; }
}
