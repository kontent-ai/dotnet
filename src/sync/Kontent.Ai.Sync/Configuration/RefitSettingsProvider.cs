using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Kontent.Ai.Sync.Configuration;

internal static class RefitSettingsProvider
{
    public static RefitSettings CreateDefaultSettings() => new()
    {
        ContentSerializer = new SystemTextJsonContentSerializer(CreateDefaultJsonSerializerOptions()),
        // ResponseBufferingHandler has read the whole body by then, so a limit would only reject it.
        MaxResponseContentLength = null,
    };

    // Every wire model names its own properties and ChangeType names its own converter, so a naming policy
    // would apply to nothing. Case-insensitive matching is not in that category and the siblings both keep
    // it: it decides how the wire name is matched against JsonPropertyName rather than being overridden by
    // it. Without it a recased `Items` would fail the page as a missing required collection.
    //
    // A required member only guarantees the property was present; an explicit null still lands in it, which
    // is what RespectNullableAnnotations refuses.
    public static JsonSerializerOptions CreateDefaultJsonSerializerOptions() => new()
    {
        PropertyNameCaseInsensitive = true,
        RespectNullableAnnotations = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
    };
}
