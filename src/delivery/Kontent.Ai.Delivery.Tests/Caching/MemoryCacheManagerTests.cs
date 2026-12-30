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
        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        using var cacheManager = FusionCacheManager.CreateMemory(memoryCache, new DeliveryCacheOptions
        {
            DefaultExpiration = TimeSpan.FromSeconds(30),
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
        await Task.Delay(TimeSpan.FromMilliseconds(400));
        await cacheManager.GetOrSetAsync("eager_key", Factory);

        var refreshed = await WaitUntilAsync(
            () => Task.FromResult(Volatile.Read(ref factoryCalls) > 1),
            timeout: expectEarlyRefresh ? TimeSpan.FromSeconds(10) : TimeSpan.FromMilliseconds(500),
            pollInterval: TimeSpan.FromMilliseconds(20));

        Assert.Equal(expectEarlyRefresh, refreshed);
    }

    [Fact]
    public async Task PurgeAsync_OverASharedMemoryCache_LeavesTheOtherClientsEntriesAlone()
    {
        // The purge marker is a key of FusionCache's own. It carries the client's prefix like everything
        // else FusionCache stores for that client, so another client sharing the memory cache never reads it.
        using var sharedCache = new MemoryCache(new MemoryCacheOptions());
        using var a = FusionCacheManager.CreateMemory(sharedCache, new DeliveryCacheOptions { KeyPrefix = "a" });
        using var b = FusionCacheManager.CreateMemory(sharedCache, new DeliveryCacheOptions { KeyPrefix = "b" });

        await PopulateCache(a, "k", new TestCacheValue { Id = 1, Name = "A" }, ["dep"]);
        await PopulateCache(b, "k", new TestCacheValue { Id = 2, Name = "B" }, ["dep"]);

        Assert.True(await ((IDeliveryCachePurger)a).PurgeAsync());

        Assert.True(await IsFactoryCalledAsync(a, "k"));
        Assert.False(await IsFactoryCalledAsync(b, "k"));
    }

    [Fact]
    public async Task FailSafe_Enabled_ServesStaleEntryAfterExpiration()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var manager = FusionCacheManager.CreateMemory(cache, new DeliveryCacheOptions
        {
            DefaultExpiration = TimeSpan.FromMilliseconds(100),
            IsFailSafeEnabled = true,
            FailSafeMaxDuration = TimeSpan.FromMinutes(5),
            FailSafeThrottleDuration = TimeSpan.FromSeconds(1)
        });

        var value = new TestCacheValue { Id = 42, Name = "Stale" };
        await PopulateCache(manager, "failsafe_key", value, ["dep1"]);

        // Poll until the TTL expires (factory is called) and verify fail-safe returns the stale value.
        TestCacheValue? failSafeResult = null;
        var expired = await WaitUntilAsync(
            async () =>
            {
                var factoryCalled = false;
                var r = await manager.GetOrSetAsync<TestCacheValue>("failsafe_key", _ =>
                {
                    factoryCalled = true;
                    throw new InvalidOperationException("Simulated API failure");
                });
                if (factoryCalled)
                {
                    failSafeResult = r?.Value;
                }
                return factoryCalled;
            },
            timeout: TimeSpan.FromSeconds(2),
            pollInterval: TimeSpan.FromMilliseconds(20));

        Assert.True(expired, "Cache entry did not expire within timeout");
        Assert.NotNull(failSafeResult);
        Assert.Equal(42, failSafeResult.Id);
        Assert.Equal("Stale", failSafeResult.Name);
    }

    [Fact]
    public async Task FailSafe_Enabled_FactoryReturnsNullAfterExpiration_DropsTheStaleEntry()
    {
        // Null is the origin's answer that there is no value, not an outage: the stale copy must not be
        // served for it, and must not be left for the next outage to serve either.
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var manager = FusionCacheManager.CreateMemory(cache, new DeliveryCacheOptions
        {
            DefaultExpiration = TimeSpan.FromMilliseconds(100),
            IsFailSafeEnabled = true,
            FailSafeMaxDuration = TimeSpan.FromMinutes(5),
            FailSafeThrottleDuration = TimeSpan.FromSeconds(1)
        });

        var value = new TestCacheValue { Id = 99, Name = "StaleFromNull" };
        await PopulateCache(manager, "failsafe_null_key", value, ["dep1"]);

        CacheResult<TestCacheValue>? resultAfterExpiry = null;
        var expired = await WaitUntilAsync(
            async () =>
            {
                var factoryCalled = false;
                resultAfterExpiry = await manager.GetOrSetAsync<TestCacheValue>("failsafe_null_key", _ =>
                {
                    factoryCalled = true;
                    return Task.FromResult<CacheEntry<TestCacheValue>?>(null);
                });
                return factoryCalled;
            },
            timeout: TimeSpan.FromSeconds(2),
            pollInterval: TimeSpan.FromMilliseconds(20));

        Assert.True(expired, "Cache entry did not expire within timeout");
        Assert.Null(resultAfterExpiry);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            manager.GetOrSetAsync<TestCacheValue>("failsafe_null_key", _ => throw new InvalidOperationException("Simulated API failure")));
    }

    [Fact]
    public async Task FailSafe_Enabled_FactoryReturnsNullAfterInvalidation_DropsTheStaleEntry()
    {
        // The webhook case: invalidation expires the entry rather than removing it, so a stale copy is
        // there to serve. The origin's answer supersedes it; an outage right after does not resurrect it.
        using var cache = new MemoryCache(new MemoryCacheOptions());
        using var manager = FusionCacheManager.CreateMemory(cache, new DeliveryCacheOptions
        {
            IsFailSafeEnabled = true,
            FailSafeMaxDuration = TimeSpan.FromMinutes(5),
            FailSafeThrottleDuration = TimeSpan.Zero
        });

        await PopulateCache(manager, "invalidated_key", new TestCacheValue { Id = 7, Name = "Gone" }, ["item_gone"]);
        await manager.InvalidateAsync(["item_gone"]);

        var answer = await manager.GetOrSetAsync<TestCacheValue>("invalidated_key", _ =>
            Task.FromResult<CacheEntry<TestCacheValue>?>(null));

        Assert.Null(answer);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            manager.GetOrSetAsync<TestCacheValue>("invalidated_key", _ => throw new InvalidOperationException("Simulated API failure")));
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
            .ConfigureFusionCache(fusion => fusion.TagsDefaultEntryOptions.Duration = TimeSpan.FromMilliseconds(100)));

        await PopulateCache(manager, "quiet_key", new TestCacheValue { Id = 1 }, ["dep1"]);
        Assert.True(await manager.InvalidateAsync(["dep1"]));
        // Reading before the configured marker expires would evict the entry and hide the bug.
        await Task.Delay(400);

        Assert.True(await IsFactoryCalledAsync(manager, "quiet_key"));
    }

    [Fact]
    public async Task GetOrSetAsync_QueryExpirationCannotOutliveTag()
    {
        using var manager = FusionCacheManager.CreateMemory(_memoryCache, new DeliveryCacheOptions
        {
            DefaultExpiration = TimeSpan.FromMilliseconds(50)
        }.ConfigureFusionCache(fusion => fusion.TagsDefaultEntryOptions.Duration = TimeSpan.FromMilliseconds(200)));

        await PopulateCache(manager, "long", new TestCacheValue { Id = 1 }, ["dep1"], TimeSpan.FromHours(1));
        Assert.True(await WaitUntilAsync(() => IsFactoryCalledAsync(manager, "long"),
            TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(20)));
    }

    [Fact]
    public async Task GetOrSetAsync_EagerRefreshReturnsNull_RemovesEntryBeforeExpiry()
    {
        using var manager = FusionCacheManager.CreateMemory(_memoryCache, new DeliveryCacheOptions
        {
            DefaultExpiration = TimeSpan.FromSeconds(30),
            EagerRefreshThreshold = 0.01f,
            IsFailSafeEnabled = true
        });
        await PopulateCache(manager, "gone", new TestCacheValue { Id = 1 }, ["item_gone"]);
        await Task.Delay(400);

        var hit = await manager.GetOrSetAsync<TestCacheValue>("gone", _ => Task.FromResult<CacheEntry<TestCacheValue>?>(null));
        Assert.NotNull(hit);
        Assert.True(await WaitUntilAsync(
            () => Task.FromResult(!_memoryCache.TryGetValue("gone", out _)),
            TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(20)));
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

        Assert.True(await ((IDeliveryCachePurger)manager).PurgeAsync());
        Assert.True(await IsFactoryCalledAsync(manager, "sized_key"));
    }

    [Fact]
    public void ConfigureFusionCacheOptions_Callback_ReceivesFusionCacheOptions()
    {
        object? receivedOptions = null;
        var options = new DeliveryCacheOptions
        {
            DefaultExpiration = TimeSpan.FromMinutes(5),
            ConfigureFusionCacheOptions = opts => receivedOptions = opts
        };

        using var memoryCache = new MemoryCache(new MemoryCacheOptions());
        using var manager = FusionCacheManager.CreateMemory(memoryCache, options);

        Assert.NotNull(receivedOptions);
        Assert.Equal("ZiggyCreatures.Caching.Fusion.FusionCacheOptions", receivedOptions.GetType().FullName);
    }
}
