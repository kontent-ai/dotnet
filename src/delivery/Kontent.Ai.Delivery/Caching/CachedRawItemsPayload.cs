using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Kontent.Ai.Delivery.ContentItems;
using Kontent.Ai.Delivery.ContentItems.Mapping;
using Kontent.Ai.Delivery.Logging;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Caching;

/// <summary>
/// Cache payload for item and listing responses, storing raw JSON strings.
/// </summary>
/// <remarks>
/// <para>
/// This class stores the raw JSON from the API response rather than hydrated C# objects.
/// This approach solves several distributed caching issues:
/// </para>
/// <list type="bullet">
/// <item><description>Raw JSON has no C# object cycles (it's just text)</description></item>
/// <item><description>Raw JSON serializes trivially without ReferenceHandler.Preserve overhead</description></item>
/// <item><description>Avoids serialization failures on complex types (rich text, custom converters)</description></item>
/// </list>
/// <para>
/// The first cache hit hydrates the raw JSON to the requested type, the same way a fetched response is.
/// Later hits on the same payload instance get that value, see <see cref="KeepRestored{T}"/>.
/// </para>
/// </remarks>
internal sealed class CachedRawItemsPayload
{
    /// <summary>
    /// Raw JSON of each content item from the API response.
    /// Item queries store exactly one entry.
    /// </summary>
    public required IReadOnlyList<string> ItemsJson { get; init; }

    /// <summary>
    /// Raw JSON of modular content items (linked items) keyed by codename.
    /// </summary>
    public required IReadOnlyDictionary<string, string> ModularContentJson { get; init; }

    /// <summary>
    /// Pagination information from listing responses.
    /// Null for single-item responses.
    /// </summary>
    public Pagination? Pagination { get; init; }

    // A private field, which System.Text.Json never writes: the stored format stays raw JSON only.
    private RestoredValue? _restored;

    /// <summary>
    /// Gets the value this payload was last restored to, if it was restored for the same key.
    /// </summary>
    internal bool TryGetRestored<T>(RestoreKey key, [NotNullWhen(true)] out T? value)
        where T : class
    {
        value = Volatile.Read(ref _restored) is { } restored && restored.Key == key ? (T)restored.Value : null;
        return value is not null;
    }

    /// <summary>
    /// Keeps a completely hydrated value for later hits and returns the one to hand out: when several hits
    /// restored the same key at once, the first to get here wins.
    /// </summary>
    /// <remarks>
    /// Only one value is kept, so options that change at run time and short-lived clients cannot pile values up.
    /// Clients or models that take turns on one entry replace each other's value.
    /// </remarks>
    internal T KeepRestored<T>(RestoreKey key, T value)
        where T : class
    {
        var current = Volatile.Read(ref _restored);
        if (current?.Key != key)
            current = Interlocked.CompareExchange(ref _restored, new RestoredValue(key, value), current);

        return current?.Key == key ? (T)current.Value : value;
    }

    internal static CachedRawItemsPayload From(RawItems raw) => new()
    {
        ItemsJson = [.. raw.Items.Select(item => item.GetRawText())],
        ModularContentJson = raw.ModularContent.ToDictionary(linked => linked.Key, linked => linked.Value.GetRawText(), StringComparer.Ordinal),
        Pagination = raw.Pagination,
    };

    /// <summary>
    /// Hydrates the payload the way the response it was stored from is, or returns what an earlier hit restored.
    /// </summary>
    internal T Restore<T>(RestoreKey key, Func<RawItems, CancellationToken, T> hydrate, ILogger logger, CancellationToken cancellationToken)
        where T : class
        => TryGetRestored<T>(key, out var restored) ? restored : KeepRestored(key, hydrate(ToRawItems(logger), cancellationToken));

    private RawItems ToRawItems(ILogger logger) => new()
    {
        Items = [.. ItemsJson.Select(json => JsonElement.Parse(json))],
        ModularContent = ModularContentJson.ToDictionary(linked => linked.Key, linked => ParseLinkedItem(linked.Key, linked.Value, logger), StringComparer.Ordinal),
        Pagination = Pagination,
    };

    private static JsonElement ParseLinkedItem(string codename, string json, ILogger logger)
    {
        try
        {
            return JsonElement.Parse(json);
        }
        catch (JsonException ex)
        {
            LoggerMessages.CacheModularContentParseFailed(logger, codename, ex);

            throw new InvalidOperationException(
                $"Failed to parse modular content JSON for '{codename}' in cached payload.",
                ex);
        }
    }

    private sealed record RestoredValue(RestoreKey Key, object Value);
}

/// <summary>Everything besides the payload that decides what a payload is restored to.</summary>
/// <param name="ModelType">The requested model. A raw cache key does not carry it.</param>
/// <param name="Mapper">
/// Stands for the services of the client's container that shape the value: the type provider, the serializer options
/// and the HTML parser are fixed for the lifetime of a mapper.
/// </param>
/// <param name="DefaultRenditionPreset">The preset applied to asset URLs.</param>
/// <param name="CustomAssetDomain">The domain asset URLs are rewritten to.</param>
internal readonly record struct RestoreKey(
    Type ModelType,
    ContentItemMapper Mapper,
    string? DefaultRenditionPreset,
    Uri? CustomAssetDomain);
