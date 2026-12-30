using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Caching;
using Microsoft.Extensions.Caching.Distributed;
using ZiggyCreatures.Caching.Fusion;
using static Kontent.Ai.Delivery.Tests.Caching.CacheManagerTestHelpers;

namespace Kontent.Ai.Delivery.Tests.Caching;

/// <summary>
/// What only the hybrid cache manager does. See <see cref="CacheManagerTests"/> for the rest.
/// </summary>
public class HybridCacheManagerTests
{
    private readonly IDistributedCache _distributedCache = NewDistributedCache();

    [Fact]
    public async Task Entry_IsReadBackByAnotherNode()
    {
        // The writing node would answer from its own memory, so only another node reads the stored copy.
        using var writer = FusionCacheManager.CreateHybrid(_distributedCache, new DeliveryCacheOptions());
        using var reader = FusionCacheManager.CreateHybrid(_distributedCache, new DeliveryCacheOptions());
        var value = new TestCacheValue { Id = 1, Name = null, Nested = new TestCacheValue { Name = "Nested", Tags = ["tag1", "tag2"] } };
        await PopulateCache(writer, "key", value, ["item_hero", "type_article"]);

        var hit = await reader.GetOrSetAsync<TestCacheValue>("key", _ => throw new InvalidOperationException("not expected"));

        Assert.False(hit!.FromFactory);
        Assert.NotSame(value, hit.Value);
        Assert.Equivalent(value, hit.Value, strict: true);
        Assert.Equal(["item_hero", "type_article"], hit.DependencyKeys);
    }

    [Fact]
    public async Task GetOrSetAsync_FactoryReturnsNullAfterInvalidation_DropsTheStaleEntryFromBothTiers()
    {
        // Null is the origin's answer, not an outage: the stale copy an invalidation left behind for
        // fail-safe is not served for it and does not survive it, in memory or in the distributed tier.
        var distributedCache = NewDistributedCache();
        var manager = FusionCacheManager.CreateHybrid(distributedCache, new DeliveryCacheOptions
        {
            IsFailSafeEnabled = true,
            FailSafeMaxDuration = TimeSpan.FromMinutes(5),
            FailSafeThrottleDuration = TimeSpan.Zero
        });

        await manager.GetOrSetAsync("gone_key", _ =>
            Task.FromResult<CacheEntry<TestCacheValue>?>(new CacheEntry<TestCacheValue>(new TestCacheValue { Id = 1, Name = "Gone" }, ["item_gone"])));
        await manager.InvalidateAsync(["item_gone"]);

        var answer = await manager.GetOrSetAsync<TestCacheValue>("gone_key", _ =>
            Task.FromResult<CacheEntry<TestCacheValue>?>(null));

        Assert.Null(answer);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            manager.GetOrSetAsync<TestCacheValue>("gone_key", _ => throw new InvalidOperationException("Simulated API failure")));

        var freshNode = FusionCacheManager.CreateHybrid(distributedCache, new DeliveryCacheOptions { IsFailSafeEnabled = true });
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            freshNode.GetOrSetAsync<TestCacheValue>("gone_key", _ => throw new InvalidOperationException("Simulated API failure")));
    }

    [Fact]
    public async Task GetOrSetAsync_EagerRefreshReturnsNull_RemovesDistributedCopy()
    {
        // The distributed copy expires first: FusionCache 2.9 and later refresh from one that outlives the memory copy.
        using var manager = FusionCacheManager.CreateHybrid(_distributedCache, new DeliveryCacheOptions
        {
            DefaultExpiration = TimeSpan.FromSeconds(30),
            EagerRefreshThreshold = 0.01f,
            IsFailSafeEnabled = true
        }.ConfigureFusionCache(fusion => fusion.DefaultEntryOptions.DistributedCacheDuration = TimeSpan.FromSeconds(20)));

        await manager.GetOrSetAsync("gone", _ => Task.FromResult<CacheEntry<string>?>(new("published", [])));
        Assert.NotNull(_distributedCache.Get("v1:gone"));
        await Task.Delay(400);

        var hit = await manager.GetOrSetAsync("gone", _ => Task.FromResult<CacheEntry<string>?>(null));
        Assert.Equal("published", hit?.Value);
        Assert.True(await WaitUntilAsync(
            () => Task.FromResult(_distributedCache.Get("v1:gone") is null),
            TimeSpan.FromSeconds(10), TimeSpan.FromMilliseconds(20)));
    }

    [Fact]
    public void TagRetention_CoversDistributedFailSafeAndJitter()
    {
        FusionCacheOptions? configured = null;
        using var manager = FusionCacheManager.CreateHybrid(_distributedCache, new DeliveryCacheOptions
        {
            IsFailSafeEnabled = true,
            JitterMaxDuration = TimeSpan.FromMinutes(5)
        }.ConfigureFusionCache(fusion =>
        {
            configured = fusion;
            fusion.DefaultEntryOptions.DistributedCacheFailSafeMaxDuration = TimeSpan.FromDays(12);
            fusion.TagsDefaultEntryOptions.DistributedCacheDuration = TimeSpan.FromMinutes(1);
        }));

        var tags = configured!.TagsDefaultEntryOptions;
        Assert.Equal(TimeSpan.FromDays(12) + TimeSpan.FromMinutes(5), tags.Duration);
        Assert.Equal(tags.Duration, tags.DistributedCacheDuration);
    }

    [Fact]
    public async Task GetOrSetAsync_DistributedCacheThrows_AnswersFromTheFactoryAndThenFromMemory()
    {
        // A distributed tier that is down is worked around: the factory answers the first call, the
        // memory tier the next, and nothing is thrown out of the query.
        var manager = FusionCacheManager.CreateHybrid(new ThrowingDistributedCache(), new DeliveryCacheOptions());
        var factoryCalls = 0;

        var first = await manager.GetOrSetAsync("outage_key", _ =>
        {
            factoryCalls++;
            return Task.FromResult<CacheEntry<TestCacheValue>?>(new CacheEntry<TestCacheValue>(new TestCacheValue { Id = 1, Name = "Origin" }, ["dep1"]));
        });
        var second = await manager.GetOrSetAsync("outage_key", _ =>
        {
            factoryCalls++;
            return Task.FromResult<CacheEntry<TestCacheValue>?>(null);
        });

        Assert.Equal(1, factoryCalls);
        Assert.True(first!.FromFactory);
        Assert.False(second!.FromFactory);
        Assert.Equal("Origin", second.Value.Name);
    }

    [Fact]
    public async Task PurgeAsync_OverASharedDistributedCache_LeavesTheOtherClientsEntriesAlone()
    {
        // The purge marker lives in the shared tier under the purging client's prefix, so the other client
        // never reads it - not even on a node of its own that has yet to read anything, which is the node
        // that would go to the shared tier for it.
        var shared = NewDistributedCache();
        var a = FusionCacheManager.CreateHybrid(shared, new DeliveryCacheOptions { KeyPrefix = "a" });
        var b = FusionCacheManager.CreateHybrid(shared, new DeliveryCacheOptions { KeyPrefix = "b" });
        await PopulateCache(a, "k", new TestCacheValue { Id = 1, Name = "A" }, ["dep"]);
        await PopulateCache(b, "k", new TestCacheValue { Id = 2, Name = "B" }, ["dep"]);

        Assert.True(await ((IDeliveryCachePurger)a).PurgeAsync());

        var freshNodeOfB = FusionCacheManager.CreateHybrid(shared, new DeliveryCacheOptions { KeyPrefix = "b" });
        Assert.False(await IsFactoryCalledAsync(freshNodeOfB, "k"));
        Assert.False(await IsFactoryCalledAsync(b, "k"));
        Assert.True(await IsFactoryCalledAsync(a, "k"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PurgeAsync_WithoutFailSafe_ExpiredEntryIsNotServedDuringAnOutage(bool readOnAnotherNode)
    {
        var shared = NewDistributedCache();
        var options = new DeliveryCacheOptions
        {
            DefaultExpiration = TimeSpan.FromMilliseconds(1),
            IsFailSafeEnabled = true,
            FailSafeThrottleDuration = TimeSpan.Zero
        };
        using var manager = FusionCacheManager.CreateHybrid(shared, options);
        using var otherNode = FusionCacheManager.CreateHybrid(shared, options);
        await PopulateCache(manager, "k", new TestCacheValue { Id = 1, Name = "Purged" }, ["dep"]);
        await Task.Delay(50);

        Assert.True(await manager.PurgeAsync(allowFailSafe: false));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            (readOnAnotherNode ? otherNode : manager).GetOrSetAsync<TestCacheValue>("k", _ => throw new InvalidOperationException("Simulated API failure")));
    }

    [Fact]
    public async Task GetOrSetAsync_ValueCannotBeSerialized_Throws()
    {
        using var manager = FusionCacheManager.CreateHybrid(_distributedCache, new DeliveryCacheOptions());
        var circular = new TestCacheValue();
        circular.Nested = circular;

        await Assert.ThrowsAsync<FusionCacheSerializationException>(() => PopulateCache(manager, "key", circular, []));
    }
}
