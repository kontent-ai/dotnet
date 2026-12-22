using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kontent.Ai.Subscription.Configuration;

internal static class RefitSettingsProvider
{
    internal static RefitSettings Create()
        => new()
        {
            ContentSerializer = new SystemTextJsonContentSerializer(new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
                PropertyNameCaseInsensitive = true,
                RespectNullableAnnotations = true,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            }),
        };
}
