using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Caching;
using Microsoft.Extensions.Caching.Memory;
using static Kontent.Ai.Delivery.Tests.Caching.CacheManagerTestHelpers;

namespace Kontent.Ai.Delivery.Tests.Caching;

/// <summary>
/// What only the memory cache manager does, and how the options reach FusionCache. See <see cref="CacheManagerTests"/> for the rest.
/// </summary>
public class MemoryCacheManagerTests
{
    private readonly MemoryCache _memoryCache = new(new MemoryCacheOptions());

    [Theory]
    [InlineData(0f, 0.01f, false)]
    [InlineData(0.01f, 0.9f, true)]
    public async Task GetOrSetAsync_EagerRefreshFollowsDeliveryCacheOptions_NotTheCallback(
        float sdkThreshold, float callbackThreshold, bool expectEarlyRefresh)
    {
        using var cacheManager = FusionCacheManager.CreateMemory(_memoryCache, new DeliveryCacheOptions
        {
            DefaultExpiration = TimeSpan.FromSeconds(10),
            EagerRefreshThreshold = sdkThreshold,
        }.ConfigureFusionCache(fusion => fusion.DefaultEntryOptions.EagerRefreshThreshold = callbackThreshold));

        var factoryCalls = 0;
        Task<CacheEntry<TestCacheValue>?> Factory(CancellationToken _)
        {
            Interlocked.Increment(ref factoryCalls);
            return Task.FromResult<CacheEntry<TestCacheValue>?>(new CacheEntry<TestCacheValue>(new TestCacheValue { Id = 1, Name = "Test" }, []));
        }

        await cacheManager.GetOrSetAsync("eager_key", Factory);
        // Past a 0.01 threshold, well short of 0.9 and of expiry: only a 0.01 threshold refreshes in the background here.
        await Task.Delay(150);
        await cacheManager.GetOrSetAsync("eager_key", Factory);

        var refreshed = await WaitUntilAsync(
            () => Task.FromResult(Volatile.Read(ref factoryCalls) > 1),
            timeout: expectEarlyRefresh ? TimeSpan.FromSeconds(10) : TimeSpan.FromMilliseconds(100),
            pollInterval: TimeSpan.FromMilliseconds(20));

        Assert.Equal(expectEarlyRefresh, refreshed);
    }

    [Fact]
    public async Task FailSafe_AfterExpiration_ServesTheStaleEntryForAnOutage_AndDropsItForNull()
    {
        using var manager = FusionCacheManager.CreateMemory(_memoryCache, new DeliveryCacheOptions
        {
            DefaultExpiration = TimeSpan.FromMilliseconds(1),
            IsFailSafeEnabled = true,
            FailSafeThrottleDuration = TimeSpan.Zero
        });
        static Task<CacheEntry<TestCacheValue>?> Outage(CancellationToken _) => throw new InvalidOperationException("Simulated API failure");
        await PopulateCache(manager, "key", new TestCacheValue { Name = "Stale" }, ["dep1"]);
        await Task.Delay(30);

        var stale = await manager.GetOrSetAsync<TestCacheValue>("key", Outage);
        Assert.Equal("Stale", stale!.Value.Name);
        Assert.True(stale.IsStale);

        // Null is the origin's answer that there is no value, not an outage: it is not answered with the stale
        // copy, and the next outage does not bring that copy back.
        Assert.Null(await manager.GetOrSetAsync<TestCacheValue>("key", _ => Task.FromResult<CacheEntry<TestCacheValue>?>(null)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => manager.GetOrSetAsync<TestCacheValue>("key", Outage));
    }

    [Fact]
    public async Task ConfigureFusionCache_DefaultEntryOptions_ReachTheWrites()
    {
        // What the consumer sets on DefaultEntryOptions is the starting point of every write. A Size of
        // 100 under a limit of 150 means the second entry does not fit and is refused - which it would not
        // be if the SDK's own Size of 1 had won.
        using var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 150 });
        using var manager = FusionCacheManager.CreateMemory(cache, new DeliveryCacheOptions()
            .ConfigureFusionCache(fusion => fusion.DefaultEntryOptions.Size = 100));

        await PopulateCache(manager, "first", new TestCacheValue { Id = 1, Name = "First" }, ["dep1"]);
        await PopulateCache(manager, "second", new TestCacheValue { Id = 2, Name = "Second" }, ["dep1"]);

        Assert.False(await IsFactoryCalledAsync(manager, "first"));
        Assert.True(await IsFactoryCalledAsync(manager, "second"));
    }

    [Fact]
    public async Task InvalidateAsync_ShortTagDuration_CannotReviveQuietEntry()
    {
        using var manager = FusionCacheManager.CreateMemory(_memoryCache, new DeliveryCacheOptions()
            .ConfigureFusionCache(fusion => fusion.TagsDefaultEntryOptions.Duration = TimeSpan.FromMilliseconds(20)));

        await PopulateCache(manager, "quiet_key", new TestCacheValue { Id = 1 }, ["dep1"]);
        Assert.True(await manager.InvalidateAsync(["dep1"]));
        // Reading before the configured marker expires would evict the entry and hide the bug.
        await Task.Delay(60);

        Assert.True(await IsFactoryCalledAsync(manager, "quiet_key"));
    }

    [Fact]
    public async Task GetOrSetAsync_QueryExpirationCannotOutliveTag()
    {
        using var manager = FusionCacheManager.CreateMemory(_memoryCache, new DeliveryCacheOptions
        {
            DefaultExpiration = TimeSpan.FromMilliseconds(20)
        }.ConfigureFusionCache(fusion => fusion.TagsDefaultEntryOptions.Duration = TimeSpan.FromMilliseconds(60)));

        await PopulateCache(manager, "long", new TestCacheValue { Id = 1 }, ["dep1"], TimeSpan.FromHours(1));
        Assert.True(await WaitUntilAsync(() => IsFactoryCalledAsync(manager, "long"),
            TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(20)));
    }

    [Fact]
    public async Task GetOrSetAsync_EagerRefreshReturnsNull_RemovesEntryBeforeExpiry()
    {
        using var manager = FusionCacheManager.CreateMemory(_memoryCache, new DeliveryCacheOptions
        {
            DefaultExpiration = TimeSpan.FromSeconds(10),
            EagerRefreshThreshold = 0.01f,
            IsFailSafeEnabled = true
        });
        await PopulateCache(manager, "gone", new TestCacheValue { Id = 1 }, ["item_gone"]);
        await Task.Delay(150);

        var hit = await manager.GetOrSetAsync<TestCacheValue>("gone", _ => Task.FromResult<CacheEntry<TestCacheValue>?>(null));
        Assert.NotNull(hit);
        Assert.True(await WaitUntilAsync(
            () => Task.FromResult(!_memoryCache.TryGetValue("gone", out _)),
            TimeSpan.FromSeconds(4), TimeSpan.FromMilliseconds(20)));
        Assert.True(await IsFactoryCalledAsync(manager, "gone"));
    }

    [Fact]
    public async Task SizeLimitedMemoryCache_WritesInvalidatesAndPurges()
    {
        // The application's memory cache may carry a size limit, and a cache with one refuses entries that
        // declare no size - so every response the manager writes declares one. Tag entries weigh nothing.
        using var cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 1000 });
        using var manager = FusionCacheManager.CreateMemory(cache, new DeliveryCacheOptions());

        await PopulateCache(manager, "sized_key", new TestCacheValue { Id = 1, Name = "Sized" }, ["dep1"]);
        Assert.False(await IsFactoryCalledAsync(manager, "sized_key"));

        await manager.InvalidateAsync(["dep1"]);
        Assert.True(await IsFactoryCalledAsync(manager, "sized_key"));

        await PopulateCache(manager, "sized_key", new TestCacheValue { Id = 2, Name = "Sized" }, ["dep1"]);
        Assert.True(await manager.PurgeAsync());
        Assert.True(await IsFactoryCalledAsync(manager, "sized_key"));
    }
}
