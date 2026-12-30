using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Kontent.Ai.Delivery.Serialization.Converters;

namespace Kontent.Ai.Delivery.Configuration;

/// <summary>
/// Provides the JSON options for the Kontent.ai Delivery SDK.
/// </summary>
internal static class RefitSettingsProvider
{
    /// <summary>
    /// Creates shared System.Text.Json options used across the SDK (Refit and internal mappers).
    /// </summary>
    public static JsonSerializerOptions CreateDefaultJsonSerializerOptions()
    {
        var jsonSerializerOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            // Above the serializer's default of 64. The number is the GraphQL API's query depth limit;
            // the Delivery API has no documented limit on JSON nesting.
            MaxDepth = 124,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver()
        };

        jsonSerializerOptions.Converters.Add(new ContentItemConverterFactory());
        jsonSerializerOptions.Converters.Add(new ContentElementConverter());
        jsonSerializerOptions.Converters.Add(new ContentElementDictionaryConverter());

        return jsonSerializerOptions;
    }
}
