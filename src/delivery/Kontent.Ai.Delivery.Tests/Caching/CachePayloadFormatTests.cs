using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Caching;
using Kontent.Ai.Delivery.Configuration;
using Kontent.Ai.Delivery.ContentTypes;
using Microsoft.Extensions.Caching.Distributed;
using ZiggyCreatures.Caching.Fusion;
using ZiggyCreatures.Caching.Fusion.Serialization.SystemTextJson;

namespace Kontent.Ai.Delivery.Tests.Caching;

/// <summary>
/// Pins what a custom cache manager persists in <see cref="CacheStorageMode.RawJson"/>, and the key
/// version that retires it. The payload is an SDK-internal shape, so a change here is invisible to
/// consumers until their store starts returning entries the new SDK cannot read.
/// </summary>
public class CachePayloadFormatTests
{
    [Fact]
    public void RawJsonPayload_SerializesToTheShapeStoresPersist()
    {
        var payload = new CachedRawItemsPayload
        {
            ItemsJson = ["{\"system\":{\"codename\":\"hero\"}}"],
            ModularContentJson = new Dictionary<string, string> { ["linked"] = "{\"system\":{}}" },
            Pagination = null
        };

        payload.KeepRestored(new RestoreKey(typeof(object), null!, null, null), "restored");

        var json = JsonSerializer.Serialize(payload);

        // Changing this string changes what every custom RawJson manager has already written to its
        // store. Bump FusionCacheManager.DistributedFormatVersion with it so the built-in manager
        // stops reading old entries, and say so in the changelog.
        json.Should().Be(
            """{"ItemsJson":["{\u0022system\u0022:{\u0022codename\u0022:\u0022hero\u0022}}"],"ModularContentJson":{"linked":"{\u0022system\u0022:{}}"},"Pagination":null}""");
    }

    [Fact]
    public void RawJsonPayload_KeepsItsRestoredValueOutOfTheDistributedStore()
    {
        var payload = new CachedRawItemsPayload { ItemsJson = ["{}"], ModularContentJson = new Dictionary<string, string>() };
        payload.KeepRestored(new RestoreKey(typeof(object), null!, null, null), "restored");
        var serializer = new FusionCacheSystemTextJsonSerializer(RefitSettingsProvider.CreateDefaultJsonSerializerOptions());

        var stored = Encoding.UTF8.GetString(serializer.Serialize(payload));

        stored.Should().Be("""{"itemsJson":["{}"],"modularContentJson":{},"pagination":null}""");
    }

    [Fact]
    public async Task HybridManager_VersionsTheKeysItWritesToTheDistributedStore()
    {
        var store = new KeyRecordingDistributedCache();
        using var manager = FusionCacheManager.CreateHybrid(store, new DeliveryCacheOptions { KeyPrefix = "prefix" });

        await manager.GetOrSetAsync("item|hero", _ => Task.FromResult<CacheEntry<string>?>(new("value", ["item_hero"])));

        store.Keys.Should().NotBeEmpty();
        // Bumping DistributedFormatVersion retires every entry a previous format wrote.
        store.Keys.Should().AllSatisfy(key => key.Should().StartWith("prefix:v1:"));
    }

    // A custom RawJson manager stores type queries as the type it is given, with whatever serializer options it has.
    [Fact]
    public void TypeResponse_IsReadBackWithPlainSerializerOptions()
    {
        const string response = """
            {"types":[{"system":{"id":"b2c14f2c-6467-460b-a70b-bca17972a33a","name":"Article","codename":"article","last_modified":"2024-01-01T00:00:00Z"},"elements":{"title":{"type":"text","name":"Title"}}}],"pagination":{"skip":0,"limit":1,"count":1,"next_page":""}}
            """;
        var fetched = JsonSerializer.Deserialize<DeliveryTypeListingResponse>(response, RefitSettingsProvider.CreateDefaultJsonSerializerOptions());

        var restored = JsonSerializer.Deserialize<DeliveryTypeListingResponse>(JsonSerializer.Serialize(fetched));

        IContentType type = restored!.Types.Should().ContainSingle().Subject;
        type.Elements["title"].Should().BeEquivalentTo(new { Type = "text", Name = "Title", Codename = "title" });
    }

    // The SDK turned off FusionCache's own key versioning, so nothing else notices when its stored format changes.
    // When this fails after an upgrade, bump FusionCacheManager.DistributedFormatVersion and update the value here.
    [Fact]
    public void FusionCache_StillWritesTheFormatTheKeyVersionStandsFor()
        => FusionCacheOptions.DistributedCacheWireFormatVersion.Should().Be("v2");

    private sealed class KeyRecordingDistributedCache : IDistributedCache
    {
        private readonly Dictionary<string, byte[]> _entries = [];

        public IReadOnlyCollection<string> Keys
        {
            get { lock (_entries) { return [.. _entries.Keys]; } }
        }

        public byte[]? Get(string key)
        {
            lock (_entries) { return _entries.TryGetValue(key, out var value) ? value : null; }
        }

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => Task.FromResult(Get(key));

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options)
        {
            lock (_entries) { _entries[key] = value; }
        }

        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
        {
            Set(key, value, options);
            return Task.CompletedTask;
        }

        public void Refresh(string key) { }
        public Task RefreshAsync(string key, CancellationToken token = default) => Task.CompletedTask;
        public void Remove(string key) { lock (_entries) { _entries.Remove(key); } }
        public Task RemoveAsync(string key, CancellationToken token = default) { Remove(key); return Task.CompletedTask; }
    }
}
