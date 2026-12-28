using Kontent.Ai.Management.Serialization.Converters;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Kontent.Ai.Management.Configuration;

/// <summary>
/// Builds the Management API Refit settings and the shared System.Text.Json options.
/// </summary>
internal static class RefitSettingsProvider
{
    public static RefitSettings CreateDefaultSettings()
        => new()
        {
            ContentSerializer = new SystemTextJsonContentSerializer(CreateDefaultJsonSerializerOptions()),
            // ResponseBufferingHandler has read the whole body by then, so a limit would only reject it.
            MaxResponseContentLength = null,
            // An error that lists many validation errors would be cut off and no longer parse.
            MaxExceptionContentLength = null,
        };

    public static JsonSerializerOptions CreateDefaultJsonSerializerOptions()
    {
        // No PropertyNamingPolicy: every model property carries an explicit JsonPropertyName attribute, so a
        // policy would have nothing to do. Case-insensitive matching is a lenient read-side fallback;
        // MaxDepth matches the Kontent.ai platform nesting limit.
        var options = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            PropertyNameCaseInsensitive = true,
            MaxDepth = 124,
            // The Management API sends some numeric values as strings (e.g. a number element's default
            // `"value": "10"` bound to decimal), so tolerate string-encoded numbers on read.
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        };

        options.Converters.Add(new BaseElementJsonConverter());
        options.Converters.Add(new ElementMetadataJsonConverter());
        options.Converters.Add(new ImageTransformationJsonConverter());
        options.Converters.Add(new AsyncValidationTaskIssueJsonConverter());
        options.Converters.Add(new ReferenceJsonConverter());
        options.Converters.Add(new UserIdentifierJsonConverter());
        options.Converters.Add(new PatchOperationJsonConverterFactory());
        options.Converters.Add(new DecimalJsonConverter());
        // allowIntegerValues: false keeps a numeric token off the wire in both directions — this is a write API,
        // and an undefined enum value must fail rather than ship as its number.
        options.Converters.Add(new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false));

        return options;
    }
}
