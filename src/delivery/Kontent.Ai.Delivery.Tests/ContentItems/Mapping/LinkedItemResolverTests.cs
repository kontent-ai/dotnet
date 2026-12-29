using System.Text.Json;
using Kontent.Ai.Delivery.Configuration;
using Kontent.Ai.Delivery.ContentItems;
using Kontent.Ai.Delivery.ContentItems.Mapping;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kontent.Ai.Delivery.Tests.ContentItems.Mapping;

public sealed class LinkedItemResolverTests
{
    [Fact]
    public void LinkedItemResolver_RegisteredItem_ReturnsThatInstance()
    {
        var resolver = CreateResolver();
        var registered = new ContentItem<DynamicElements> { System = null!, Elements = null! };

        var context = new MappingContext
        {
            ModularContent = new Dictionary<string, JsonElement>
            {
                ["on_roasts"] = ParseJsonElement(
                    """
                    {
                      "system": {
                        "type": "article"
                      }
                    }
                    """)
            },
            CancellationToken = CancellationToken.None
        };
        context.Items["on_roasts"] = registered;

        var result = resolver.Resolve("on_roasts", context);

        Assert.Same(registered, result);
    }

    [Fact]
    public void LinkedItemResolver_MissingModularContent_ReturnsNullWithoutThrow()
    {
        var resolver = CreateResolver();
        var context = new MappingContext
        {
            ModularContent = null,
            CancellationToken = CancellationToken.None
        };

        var result = resolver.Resolve("missing_item", context);

        Assert.Null(result);
    }

    private static LinkedItemResolver CreateResolver()
    {
        var jsonOptions = RefitSettingsProvider.CreateDefaultJsonSerializerOptions();
        var typingStrategy = new ItemTypingStrategy(new TypeProvider(), NullLogger<ItemTypingStrategy>.Instance);
        var deserializer = new ContentDeserializer(jsonOptions);
        return new LinkedItemResolver(typingStrategy, deserializer, NullLogger<LinkedItemResolver>.Instance);
    }

    private static JsonElement ParseJsonElement(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }
}
