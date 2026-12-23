using System.Collections.Concurrent;
using System.Text.Json;

namespace Kontent.Ai.Delivery.ContentItems.Mapping;

/// <summary>
/// Centralized content item mapper for converting JSON element envelopes to strongly-typed model properties.
/// Handles post-deserialization hydration of complex element types (rich text, assets, taxonomy, linked items).
/// </summary>
internal sealed class ContentItemMapper(
    ItemTypingStrategy typingStrategy,
    ContentDeserializer deserializer,
    ElementValueMapper elementValueMapper,
    LinkedItemResolver linkedItemResolver)
{
    private static readonly ConcurrentDictionary<Type, PropertyMappingInfo[]> _propertyCache = new();

    /// <summary>
    /// Maps the elements of the items of one response, and of every item they link to.
    /// Items in dynamic mode keep their raw JSON envelopes.
    /// </summary>
    public void CompleteItems(
        IEnumerable<IContentItem> roots,
        IReadOnlyDictionary<string, JsonElement>? modularContent,
        string? defaultRenditionPreset = null,
        Uri? customAssetDomain = null,
        CancellationToken cancellationToken = default)
    {
        var context = new MappingContext
        {
            ModularContent = modularContent,
            DefaultRenditionPreset = defaultRenditionPreset,
            CustomAssetDomain = customAssetDomain,
            CancellationToken = cancellationToken
        };

        // Every root is known before the first is mapped, so a link to a root is that root whatever their order.
        foreach (var root in roots)
        {
            context.Items.TryAdd(root.System.Codename, root);
            context.Pending.Enqueue(root);
        }

        Func<string, object?> getLinkedItem = codename => linkedItemResolver.Resolve(codename, context);

        while (context.Pending.TryDequeue(out var item))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (item.Elements is not IDynamicElements && TryGetRawElements(item, out var rawElements))
                MapElements(item.Elements!, rawElements, getLinkedItem, context);
        }
    }

    /// <summary>
    /// Replaces each dynamic item by the item a link to it would be: the model the type provider has for its content
    /// type, or <see cref="DynamicElements"/>.
    /// </summary>
    internal IReadOnlyList<IContentItem> RuntimeTypeItems(
        IReadOnlyList<IContentItem<IDynamicElements>> dynamicItems,
        IReadOnlyDictionary<string, JsonElement>? modularContent,
        string? defaultRenditionPreset = null,
        Uri? customAssetDomain = null,
        CancellationToken cancellationToken = default)
    {
        var items = new List<IContentItem>(dynamicItems.Count);

        foreach (var dynamicItem in dynamicItems)
        {
            cancellationToken.ThrowIfCancellationRequested();
            items.Add(ToRuntimeType(dynamicItem));
        }

        CompleteItems(items, modularContent, defaultRenditionPreset, customAssetDomain, cancellationToken);
        return items;
    }

    private IContentItem ToRuntimeType(IContentItem<IDynamicElements> item)
    {
        if (item is not IRawContentItem { RawItemJson: { } raw })
            return item;

        var modelType = typingStrategy.ResolveModelType(ContentItemJsonHelper.ExtractContentType(raw));

        // Without a model only the declared type differs from a link's, so the item is not read again.
        return ModelTypeHelper.IsDynamic(modelType)
            && item is ContentItem<IDynamicElements> { Elements: DynamicElements elements } read
                ? new ContentItem<DynamicElements> { System = read.System, Elements = elements, RawItemJson = raw }
                : deserializer.Deserialize(raw, modelType);
    }

    private void MapElements(
        object elements,
        JsonElement rawElements,
        Func<string, object?> getLinkedItem,
        MappingContext context)
    {
        var properties = _propertyCache.GetOrAdd(elements.GetType(), PropertyMappingInfo.CreateMappings);

        foreach (var prop in properties)
        {
            context.CancellationToken.ThrowIfCancellationRequested();

            if (!rawElements.TryGetProperty(prop.ElementCodename, out var envelope) ||
                envelope.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var value = elementValueMapper.MapElement(prop, envelope, getLinkedItem, context);
            if (value is not null)
            {
                prop.SetValue(elements, value);
            }
        }
    }

    // Without the raw JSON there is nothing to map, and the model would be returned empty as if the item were.
    private static bool TryGetRawElements(IContentItem item, out JsonElement rawElements) =>
        item is IRawContentItem { RawItemJson: { } raw }
            ? raw.TryGetProperty("elements", out rawElements) && rawElements.ValueKind == JsonValueKind.Object
            : throw new InvalidOperationException(
                $"Content item '{item.System.Codename}' carries no raw JSON to map its model from. " +
                "It was not deserialized by the SDK's content item converter.");
}
