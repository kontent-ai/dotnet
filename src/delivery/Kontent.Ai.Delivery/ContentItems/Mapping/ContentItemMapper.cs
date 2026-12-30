using System.Collections.Concurrent;
using System.Text.Json;

namespace Kontent.Ai.Delivery.ContentItems.Mapping;

/// <summary>
/// Centralized content item mapper for converting JSON element envelopes to strongly-typed model properties.
/// Handles post-deserialization hydration of complex element types (rich text, assets, taxonomy, linked items).
/// </summary>
internal sealed class ContentItemMapper(
    ItemTypingStrategy typingStrategy,
    ElementValueMapper elementValueMapper,
    LinkedItemResolver linkedItemResolver)
{
    private static readonly ConcurrentDictionary<Type, PropertyMappingInfo[]> _propertyCache = new();

    /// <summary>
    /// Creates the items of one response as <typeparamref name="TModel"/>, and maps every item they link to.
    /// </summary>
    public IReadOnlyList<ContentItem<TModel>> Map<TModel>(
        RawItems raw,
        string? defaultRenditionPreset = null,
        Uri? customAssetDomain = null,
        CancellationToken cancellationToken = default)
        => [.. Map(raw, _ => typeof(TModel), defaultRenditionPreset, customAssetDomain, cancellationToken).Cast<ContentItem<TModel>>()];

    /// <summary>
    /// Creates each item as the model the type provider has for its content type, or as <see cref="DynamicElements"/>.
    /// </summary>
    public IReadOnlyList<IContentItem> MapRuntimeTyped(
        RawItems raw,
        string? defaultRenditionPreset = null,
        Uri? customAssetDomain = null,
        CancellationToken cancellationToken = default)
        => Map(raw, json => typingStrategy.ResolveModelType(ContentItemJsonHelper.ExtractContentType(json)), defaultRenditionPreset, customAssetDomain, cancellationToken);

    private List<IContentItem> Map(
        RawItems raw,
        Func<JsonElement, Type> modelTypeOf,
        string? defaultRenditionPreset,
        Uri? customAssetDomain,
        CancellationToken cancellationToken)
    {
        var context = new MappingContext
        {
            ModularContent = raw.ModularContent,
            DefaultRenditionPreset = defaultRenditionPreset,
            CustomAssetDomain = customAssetDomain,
            CancellationToken = cancellationToken
        };

        // Every root is known before the first is mapped, so a link to a root is that root whatever their order.
        var items = new List<IContentItem>(raw.Items.Count);
        foreach (var json in raw.Items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = ContentItemFactory.Create(json, modelTypeOf(json));
            items.Add(item);
            context.Add(item, json);
        }

        Func<string, object?> getLinkedItem = codename => linkedItemResolver.Resolve(codename, context);

        while (context.Pending.TryDequeue(out var pending))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (pending.Item.Elements is not IDynamicElements
                && pending.Json.TryGetProperty("elements", out var elements)
                && elements.ValueKind == JsonValueKind.Object)
            {
                MapElements(pending.Item.Elements!, elements, getLinkedItem, context);
            }
        }

        return items;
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
}
