using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Kontent.Ai.Delivery.ContentItems;

/// <summary>
/// Creates items from their JSON. A dynamic item is complete; a typed one has an empty model, which
/// <see cref="Mapping.ContentItemMapper"/> fills.
/// </summary>
internal static class ContentItemFactory
{
    // The explicit resolver keeps this working in an application that turned reflection-based serialization off.
    private static readonly JsonSerializerOptions _systemOptions = new() { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

    private static readonly ConcurrentDictionary<Type, Func<JsonElement, IContentItem>> _factories = new();

    /// <summary>For a model type known only at run time.</summary>
    public static IContentItem Create(JsonElement json, Type modelType)
        => _factories.GetOrAdd(modelType, static type =>
            new Func<JsonElement, IContentItem>(Create<object>).Method.GetGenericMethodDefinition()
                .MakeGenericMethod(type)
                .CreateDelegate<Func<JsonElement, IContentItem>>())(json);

    public static ContentItem<TModel> Create<TModel>(JsonElement json)
    {
        if (!json.TryGetProperty("system", out var system))
            throw new JsonException("Missing required 'system' property in content item JSON.");

        return new ContentItem<TModel>
        {
            System = system.Deserialize<ContentItemSystemAttributes>(_systemOptions)
                ?? throw new JsonException("Failed to deserialize 'system' property in content item JSON."),
            Elements = ModelTypeHelper.IsDynamic<TModel>()
                ? (TModel)(IDynamicElements)ReadDynamicElements(json)
                : Activator.CreateInstance<TModel>(),
        };
    }

    private static DynamicElements ReadDynamicElements(JsonElement json) => new(
        json.TryGetProperty("elements", out var elements) && elements.ValueKind == JsonValueKind.Object
            ? elements.EnumerateObject().ToDictionary(element => element.Name, element => element.Value, StringComparer.Ordinal)
            : new Dictionary<string, JsonElement>(StringComparer.Ordinal));
}
