using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Caching;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using ZiggyCreatures.Caching.Fusion;
using static Kontent.Ai.Delivery.Tests.Caching.CacheManagerTestHelpers;

namespace Kontent.Ai.Delivery.Tests.Caching;

/// <summary>
/// What the memory and the hybrid cache manager have in common.
/// </summary>
public class CacheManagerTests
{
    private readonly MemoryCache _memoryCache = new(new MemoryCacheOptions());
    private readonly MemoryDistributedCache _distributedCache = NewDistributedCache();

    // Managers made by one test share its storage, as clients of one application do.
    private FusionCacheManager Create(bool hybrid, DeliveryCacheOptions? options = null) => hybrid
        ? FusionCacheManager.CreateHybrid(_distributedCache, options ?? new DeliveryCacheOptions())
        : FusionCacheManager.CreateMemory(_memoryCache, options ?? new DeliveryCacheOptions());

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetOrSetAsync_TheFactoryAnswersTheFirstCall_TheCacheTheSecond(bool hybrid)
    {
        using var manager = Create(hybrid);

        var miss = await manager.GetOrSetAsync("key", _ => Task.FromResult<CacheEntry<string>?>(new("first", ["dep1", "dep2"])));
        var hit = await manager.GetOrSetAsync("key", _ => Task.FromResult<CacheEntry<string>?>(new("second", [])));

        Assert.Equal("first", miss!.Value);
        Assert.True(miss.FromFactory);
        Assert.Equal("first", hit!.Value);
        Assert.False(hit.FromFactory);
        Assert.False(hit.IsStale);
        Assert.Equal(["dep1", "dep2"], hit.DependencyKeys);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetOrSetAsync_FactoryReturnsNull_ReturnsNullAndIsNotCached(bool hybrid)
    {
        using var manager = Create(hybrid);

        Assert.Null(await manager.GetOrSetAsync<string>("key", _ => Task.FromResult<CacheEntry<string>?>(null)));
        Assert.True(await IsFactoryCalledAsync(manager, "key"));
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(false, "")]
    [InlineData(false, "   ")]
    [InlineData(true, null)]
    [InlineData(true, "")]
    [InlineData(true, "   ")]
    public async Task GetOrSetAsync_InvalidKey_Throws(bool hybrid, string? key)
    {
        using var manager = Create(hybrid);

        await Assert.ThrowsAnyAsync<ArgumentException>(() => PopulateCache(manager, key!, new TestCacheValue(), []));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task GetOrSetAsync_EntryExpires(bool hybrid, bool perCall)
    {
        var expiration = TimeSpan.FromMilliseconds(80);
        using var manager = Create(hybrid, new DeliveryCacheOptions { DefaultExpiration = perCall ? TimeSpan.FromHours(1) : expiration });

        await PopulateCache(manager, "key", new TestCacheValue(), [], perCall ? expiration : null);

        Assert.True(await WaitUntilAsync(
            () => IsFactoryCalledAsync(manager, "key"),
            timeout: TimeSpan.FromSeconds(5),
            pollInterval: TimeSpan.FromMilliseconds(20)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvalidateAsync_EvictsEveryEntryWithOneOfTheKeys_AndNoOther(bool hybrid)
    {
        using var manager = Create(hybrid);
        await PopulateCache(manager, "a", new TestCacheValue(), ["item_hero", "shared"]);
        await PopulateCache(manager, "b", new TestCacheValue(), ["shared"]);
        await PopulateCache(manager, "c", new TestCacheValue(), ["item_other"]);
        await PopulateCache(manager, "d", new TestCacheValue(), ["item_unrelated"]);

        // The SDK tags lower-case; a webhook handler that copies a codename from a payload in another
        // casing must still evict.
        Assert.True(await manager.InvalidateAsync(["shared", " ITEM_OTHER "]));

        Assert.True(await IsFactoryCalledAsync(manager, "a"));
        Assert.True(await IsFactoryCalledAsync(manager, "b"));
        Assert.True(await IsFactoryCalledAsync(manager, "c"));
        Assert.False(await IsFactoryCalledAsync(manager, "d"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvalidateAsync_NothingToEvict_ReturnsTrue(bool hybrid)
    {
        using var manager = Create(hybrid);
        await PopulateCache(manager, "key", new TestCacheValue(), ["dep"]);

        Assert.True(await manager.InvalidateAsync(null!));
        Assert.True(await manager.InvalidateAsync([]));
        Assert.True(await manager.InvalidateAsync(["unknown", null!, "", "   "]));

        Assert.False(await IsFactoryCalledAsync(manager, "key"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetOrSetAsync_BlankAndRepeatedDependencies_DoNotStopTheOthersFromEvicting(bool hybrid)
    {
        using var manager = Create(hybrid);
        await PopulateCache(manager, "key", new TestCacheValue(), ["dep1", null!, "", "   ", "dep1", "dep2"]);

        var hit = await manager.GetOrSetAsync<TestCacheValue>("key", _ => throw new InvalidOperationException("not expected"));
        Assert.Equal(["dep1", "dep2"], hit!.DependencyKeys);

        await manager.InvalidateAsync(["dep2"]);

        Assert.True(await IsFactoryCalledAsync(manager, "key"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LongKeysAndManyDependencies_AreSupported(bool hybrid)
    {
        using var manager = Create(hybrid);
        var key = new string('k', 1000);
        string[] dependencies = [.. Enumerable.Range(0, 100).Select(i => $"dep_{i}"), new string('d', 1000)];
        await PopulateCache(manager, key, new TestCacheValue(), dependencies);
        Assert.False(await IsFactoryCalledAsync(manager, key));

        var otherKeys = Enumerable.Range(0, 100).Select(i => $"other_{i}").ToArray();
        foreach (var other in otherKeys)
            await PopulateCache(manager, other, new TestCacheValue(), [other]);

        Assert.True(await manager.InvalidateAsync([.. otherKeys, dependencies[^1]]));

        Assert.True(await IsFactoryCalledAsync(manager, key));
        foreach (var other in otherKeys)
            Assert.True(await IsFactoryCalledAsync(manager, other), other);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DurationsOfTheOptions_ReachFusionCache(bool hybrid)
    {
        FusionCacheEntryOptions? entry = null;
        var options = new DeliveryCacheOptions
        {
            DefaultExpiration = TimeSpan.FromMinutes(1),
            FailSafeMaxDuration = TimeSpan.FromMinutes(2),
            FailSafeThrottleDuration = TimeSpan.FromMinutes(3),
            JitterMaxDuration = TimeSpan.FromMinutes(4),
        }.ConfigureFusionCache(fusion => entry = fusion.DefaultEntryOptions);

        using var manager = Create(hybrid, options);

        Assert.Equal(
            [options.DefaultExpiration, options.FailSafeMaxDuration, options.FailSafeThrottleDuration, options.JitterMaxDuration],
            [entry!.Duration, entry.FailSafeMaxDuration, entry.FailSafeThrottleDuration, entry.JitterMaxDuration]);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task PurgeAsync_EvictsEarlierEntries_AndKeepsThemForAnOutageOnlyIfAllowed(bool hybrid, bool allowFailSafe)
    {
        using var manager = Create(hybrid, new DeliveryCacheOptions { IsFailSafeEnabled = true, FailSafeThrottleDuration = TimeSpan.Zero });
        await PopulateCache(manager, "old1", new TestCacheValue { Id = 42 }, ["dep"]);
        await PopulateCache(manager, "old2", new TestCacheValue(), []);

        Assert.True(await manager.PurgeAsync(allowFailSafe));
        await PopulateCache(manager, "new", new TestCacheValue(), ["dep"]);

        var failure = new InvalidOperationException("Simulated API failure");
        var called = false;
        Task<CacheResult<TestCacheValue>?> ReadAsync() => manager.GetOrSetAsync<TestCacheValue>("old1", _ =>
        {
            called = true;
            throw failure;
        });

        if (allowFailSafe)
        {
            var result = await ReadAsync();
            Assert.True(result!.IsStale);
            Assert.Equal(42, result.Value.Id);
        }
        else
        {
            Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(ReadAsync));
        }
        Assert.True(called);
        Assert.True(await IsFactoryCalledAsync(manager, "old2"));
        Assert.False(await IsFactoryCalledAsync(manager, "new"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task KeyPrefix_KeepsClientsOnOneStorageApart(bool hybrid)
    {
        using var unprefixed = Create(hybrid);
        using var a = Create(hybrid, new DeliveryCacheOptions { KeyPrefix = "a" });
        using var b = Create(hybrid, new DeliveryCacheOptions { KeyPrefix = "b" });
        FusionCacheManager[] managers = [unprefixed, a, b];

        foreach (var (id, manager) in managers.Index())
        {
            Assert.True(await IsFactoryCalledAsync(manager, "key"));
            await PopulateCache(manager, "key", new TestCacheValue { Id = id }, ["dep"]);
        }

        foreach (var (id, manager) in managers.Index())
        {
            var hit = await manager.GetOrSetAsync<TestCacheValue>("key", _ => throw new InvalidOperationException("not expected"));
            Assert.Equal(id, hit!.Value.Id);
        }

        await a.InvalidateAsync(["dep"]);

        Assert.False(await IsFactoryCalledAsync(unprefixed, "key"));
        Assert.True(await IsFactoryCalledAsync(a, "key"));
        Assert.False(await IsFactoryCalledAsync(b, "key"));

        Assert.True(await b.PurgeAsync());

        Assert.False(await IsFactoryCalledAsync(unprefixed, "key"));
        Assert.True(await IsFactoryCalledAsync(b, "key"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OverlappingCalls_KeepClientsApart(bool hybrid)
    {
        using var a = Create(hybrid, new DeliveryCacheOptions { KeyPrefix = "a" });
        using var b = Create(hybrid, new DeliveryCacheOptions { KeyPrefix = "b" });
        var keys = Enumerable.Range(0, 25).Select(i => $"key_{i}").ToArray();

        // Both stores answer synchronously, so without Task.Run each call would finish before the next one starts.
        await Task.WhenAll(keys.SelectMany(key => new[]
        {
            Task.Run(() => PopulateCache(a, key, new TestCacheValue(), ["dep"])),
            Task.Run(() => PopulateCache(b, key, new TestCacheValue(), ["dep"]))
        }));
        await Task.WhenAll(Enumerable.Range(0, 25).Select(_ => Task.Run(() => a.InvalidateAsync(["dep"]))));

        Assert.All(await Task.WhenAll(keys.Select(key => IsFactoryCalledAsync(a, key))), Assert.True);
        Assert.All(await Task.WhenAll(keys.Select(key => IsFactoryCalledAsync(b, key))), Assert.False);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OutageAfterInvalidation_ServesTheStaleEntry_OnlyWithFailSafe(bool hybrid)
    {
        using var failSafe = Create(hybrid, new DeliveryCacheOptions { KeyPrefix = "on", IsFailSafeEnabled = true, FailSafeThrottleDuration = TimeSpan.Zero });
        using var noFailSafe = Create(hybrid, new DeliveryCacheOptions { KeyPrefix = "off" });
        foreach (var manager in new[] { failSafe, noFailSafe })
        {
            await PopulateCache(manager, "key", new TestCacheValue { Name = "Stale" }, ["dep"]);
            await manager.InvalidateAsync(["dep"]);
        }

        static Task<CacheEntry<TestCacheValue>?> Outage(CancellationToken _) => throw new InvalidOperationException("Simulated API failure");
        var stale = await failSafe.GetOrSetAsync<TestCacheValue>("key", Outage);

        Assert.Equal("Stale", stale!.Value.Name);
        Assert.True(stale.IsStale);
        Assert.False(stale.FromFactory);
        await Assert.ThrowsAsync<InvalidOperationException>(() => noFailSafe.GetOrSetAsync<TestCacheValue>("key", Outage));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NullAfterInvalidation_DropsTheStaleEntry(bool hybrid)
    {
        // The webhook case: invalidation expires the entry rather than removing it, so a stale copy is there to
        // serve. The origin's answer supersedes it, in every tier: the second manager has only the shared one.
        var options = new DeliveryCacheOptions { IsFailSafeEnabled = true, FailSafeThrottleDuration = TimeSpan.Zero };
        using var manager = Create(hybrid, options);
        await PopulateCache(manager, "key", new TestCacheValue(), ["dep"]);
        await manager.InvalidateAsync(["dep"]);

        Assert.Null(await manager.GetOrSetAsync<TestCacheValue>("key", _ => Task.FromResult<CacheEntry<TestCacheValue>?>(null)));

        using var freshManager = Create(hybrid, options);
        foreach (var reader in new[] { manager, freshManager })
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                reader.GetOrSetAsync<TestCacheValue>("key", _ => throw new InvalidOperationException("Simulated API failure")));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CanceledToken_Throws(bool hybrid)
    {
        using var manager = Create(hybrid);
        var canceled = new CancellationToken(canceled: true);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            manager.GetOrSetAsync("key", _ => Task.FromResult<CacheEntry<string>?>(new("value", [])), cancellationToken: canceled));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => manager.InvalidateAsync(["dep"], canceled));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => manager.PurgeAsync(cancellationToken: canceled));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Dispose_CanBeRepeated_AndStopsFurtherUse(bool hybrid)
    {
        var manager = Create(hybrid);
        await PopulateCache(manager, "key", new TestCacheValue(), ["dep"]);

        manager.Dispose();
        manager.Dispose();

        var exception = await Assert.ThrowsAsync<ObjectDisposedException>(() => IsFactoryCalledAsync(manager, "key"));
        Assert.Equal(typeof(FusionCacheManager).FullName, exception.ObjectName);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => manager.InvalidateAsync(["dep"]));
        await Assert.ThrowsAsync<ObjectDisposedException>(() => manager.PurgeAsync());
    }
}
