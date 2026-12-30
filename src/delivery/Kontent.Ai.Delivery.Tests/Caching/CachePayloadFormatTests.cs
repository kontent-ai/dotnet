using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Caching;
using Kontent.Ai.Delivery.Configuration;
using Kontent.Ai.Delivery.ContentTypes;
using Microsoft.Extensions.Logging.Abstractions;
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

    // A damaged linked item fails the restore rather than going missing from it.
    [Theory]
    [InlineData("{ this is not valid json }")]
    [InlineData("")]
    public void Restore_WithACorruptedLinkedItem_ThrowsNamingIt(string corrupted)
    {
        var payload = new CachedRawItemsPayload
        {
            ItemsJson = [],
            ModularContentJson = new Dictionary<string, string> { ["valid"] = """{"system":{}}""", ["damaged"] = corrupted }
        };

        var exception = Assert.Throws<InvalidOperationException>(
            () => payload.Restore(new RestoreKey(typeof(object), null!, null, null), (raw, _) => raw, NullLogger.Instance, CancellationToken.None));

        Assert.Contains("damaged", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HybridManager_VersionsTheKeysItWritesToTheDistributedStore()
    {
        var store = CacheManagerTestHelpers.NewDistributedCache();
        using var manager = FusionCacheManager.CreateHybrid(store, new DeliveryCacheOptions { KeyPrefix = "prefix" });

        await manager.GetOrSetAsync("item|hero", _ => Task.FromResult<CacheEntry<string>?>(new("value", ["item_hero"])));

        // Bumping DistributedFormatVersion retires every entry a previous format wrote.
        store.Get("prefix:v1:item|hero").Should().NotBeNull();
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
}
