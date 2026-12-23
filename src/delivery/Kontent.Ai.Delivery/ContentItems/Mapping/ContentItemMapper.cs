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
    /// Completes element hydration on a deserialized content item.
    /// Called by query builders after initial deserialization to populate
    /// complex element types (rich text, assets, taxonomy, linked items).
    /// </summary>
    /// <param name="item">The partially deserialized content item.</param>
    /// <param name="modularContent">Dictionary of linked items from API response.</param>
    /// <param name="defaultRenditionPreset">Optional default asset rendition preset codename used when mapping asset URLs.</param>
    /// <param name="customAssetDomain">Optional custom domain for rewriting asset URLs.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public void CompleteItem<TModel>(
        IContentItem<TModel> item,
        IReadOnlyDictionary<string, JsonElement>? modularContent,
        string? defaultRenditionPreset = null,
        Uri? customAssetDomain = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryGetRawElements(item, out var rawElements))
        {
            return;
        }

        var context = new MappingContext
        {
            ModularContent = modularContent,
            DefaultRenditionPreset = defaultRenditionPreset,
            CustomAssetDomain = customAssetDomain,
            CancellationToken = cancellationToken
        };

        // Register root item to enable circular references back to it
        // (e.g., A -> B -> A should return the same A instance).
        context.ItemsBeingHydrated[item.System.Codename] = item;

        MapElements(item.Elements!, rawElements, context);
    }

    /// <summary>
    /// Attempts to resolve a content item to its runtime type based on the registered ITypeProvider.
    /// If the type provider returns a mapping for the content type, the item is deserialized and hydrated
    /// to that type. Otherwise, returns null to indicate the caller should keep the dynamic version.
    /// </summary>
    /// <param name="rawItemJson">The full JSON of the content item.</param>
    /// <param name="modularContent">Dictionary of linked items from API response.</param>
    /// <param name="defaultRenditionPreset">Optional default asset rendition preset codename used when mapping asset URLs.</param>
    /// <param name="customAssetDomain">Optional custom domain for rewriting asset URLs.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>
    /// The runtime-typed item, or null if no type mapping exists (caller should keep dynamic version).
    /// </returns>
    public IContentItem? TryRuntimeTypeItem(
        JsonElement rawItemJson,
        IReadOnlyDictionary<string, JsonElement>? modularContent,
        string? defaultRenditionPreset = null,
        Uri? customAssetDomain = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var contentType = ContentItemJsonHelper.ExtractContentType(rawItemJson);
        var modelType = typingStrategy.ResolveModelType(contentType);

        // Skip runtime typing if no mapping exists (falls back to DynamicElements).
        if (ModelTypeHelper.IsDynamic(modelType))
        {
            return null;
        }

        // Deserialize to the runtime type.
        var contentItem = deserializer.Deserialize(rawItemJson, modelType);

        // Hydrate complex elements.
        var context = new MappingContext
        {
            ModularContent = modularContent,
            DefaultRenditionPreset = defaultRenditionPreset,
            CustomAssetDomain = customAssetDomain,
            CancellationToken = cancellationToken
        };

        // The root is registered before hydration, as in CompleteItem, so a linked item that refers
        // back to it gets this instance rather than a second copy of the root.
        context.ItemsBeingHydrated[contentItem.System.Codename] = contentItem;

        HydrateContentItemIfNeeded(contentItem, modelType, context);

        return contentItem;
    }

    /// <summary>
    /// Attempts runtime type resolution for a collection of dynamic items.
    /// Items with type provider mappings are resolved to strongly-typed models;
    /// items without mappings are kept as dynamic.
    /// </summary>
    /// <param name="dynamicItems">Collection of dynamic content items.</param>
    /// <param name="modularContent">Dictionary of linked items from API response.</param>
    /// <param name="defaultRenditionPreset">Optional default asset rendition preset codename used when mapping asset URLs.</param>
    /// <param name="customAssetDomain">Optional custom domain for rewriting asset URLs.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Collection of items with runtime typing applied where possible.</returns>
    internal IReadOnlyList<IContentItem> RuntimeTypeItems(
        IReadOnlyList<IContentItem<IDynamicElements>> dynamicItems,
        IReadOnlyDictionary<string, JsonElement>? modularContent,
        string? defaultRenditionPreset = null,
        Uri? customAssetDomain = null,
        CancellationToken cancellationToken = default)
    {
        var result = new List<IContentItem>(dynamicItems.Count);

        foreach (var dynamicItem in dynamicItems)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (dynamicItem is IRawContentItem rawContentItem && rawContentItem.RawItemJson.HasValue)
            {
                var runtimeItem = TryRuntimeTypeItem(
                    rawContentItem.RawItemJson.Value,
                    modularContent,
                    defaultRenditionPreset,
                    customAssetDomain,
                    cancellationToken);

                if (runtimeItem != null)
                {
                    result.Add(runtimeItem);
                    continue;
                }
            }

            // Fall back to dynamic.
            result.Add(dynamicItem);
        }

        return result;
    }

    /// <summary>
    /// Maps element JSON envelopes to model properties.
    /// Used for post-deserialization completion of complex types.
    /// </summary>
    internal void MapElements(
        object elements,
        JsonElement rawElements,
        MappingContext context)
    {
        context.CancellationToken.ThrowIfCancellationRequested();

        if (rawElements.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        var elementsType = elements.GetType();
        var properties = _propertyCache.GetOrAdd(elementsType, PropertyMappingInfo.CreateMappings);
        var getLinkedItem = CreateLinkedItemResolver(context);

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

    private Func<string, object?> CreateLinkedItemResolver(MappingContext context) =>
        codename => linkedItemResolver.Resolve(codename, context, HydrateContentItemIfNeeded);

    /// <summary>
    /// Hydrates a content item's complex elements if it's not in dynamic mode.
    /// </summary>
    private void HydrateContentItemIfNeeded(IContentItem contentItem, Type modelType, MappingContext context)
    {
        // Skip hydration for dynamic mode items (they keep raw JSON envelopes).
        if (ModelTypeHelper.IsDynamic(modelType))
        {
            return;
        }

        if (TryGetRawElements(contentItem, out var rawElements))
        {
            MapElements(contentItem.Elements!, rawElements, context);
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
