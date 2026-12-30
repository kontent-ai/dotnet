using System.Text.Json;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.ContentItems;
using Microsoft.Extensions.DependencyInjection;

namespace Kontent.Ai.Delivery.Tests.Extensions;

/// <summary>
/// Registering <see cref="JsonSerializerOptions"/> is an ordinary thing for an application to do, and it
/// must not reach the SDK's deserializer. One that arrives without <c>ContentItemConverterFactory</c>
/// captures no raw item JSON, so hydration finds nothing and typed models come back empty - a failure
/// with no exception and no log line to follow.
/// </summary>
public class SharedJsonOptionsTests
{
    private const string EnvironmentId = "d79786fb-042c-47ec-8e5c-beaf93e38b84";

    [Fact]
    public void ApplicationRegistration_IsStillTheOneTheApplicationResolves()
    {
        var applicationOptions = new JsonSerializerOptions { WriteIndented = true };

        using var provider = BuildProvider(applicationOptions);

        Assert.Same(applicationOptions, provider.GetRequiredService<JsonSerializerOptions>());
    }

    [Fact]
    public void Deserializer_StillCapturesRawItemJson_WhenTheApplicationRegistersItsOwnOptions()
    {
        // The consequence the wiring exists for: no captured raw JSON means hydration has nothing to map
        // from, and a typed model comes back empty without anything being thrown or logged.
        using var provider = BuildProvider(new JsonSerializerOptions());

        var item = provider.GetRequiredService<ContentDeserializer>()
            .Deserialize<IDynamicElements>(JsonSerializer.Deserialize<JsonElement>(ItemJson));

        Assert.True(((IRawContentItem)item).RawItemJson.HasValue);
    }

    private static ServiceProvider BuildProvider(JsonSerializerOptions applicationOptions)
    {
        var services = new ServiceCollection();
        services.AddSingleton(applicationOptions);
        services.AddDeliveryClient(d => d.Options.Configure(o => o.EnvironmentId = EnvironmentId));

        return services.BuildServiceProvider();
    }

    private const string ItemJson = """
    {
        "system": {
            "id": "00000000-0000-0000-0000-000000000001",
            "name": "Test",
            "codename": "test",
            "type": "article",
            "collection": "default",
            "workflow": "default",
            "workflow_step": "published",
            "language": "en-US",
            "last_modified": "2024-01-01T00:00:00Z",
            "sitemap_locations": []
        },
        "elements": {}
    }
    """;
}
