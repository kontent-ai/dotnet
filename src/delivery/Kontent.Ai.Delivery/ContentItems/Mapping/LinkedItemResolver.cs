using Kontent.Ai.Delivery.Logging;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.ContentItems.Mapping;

internal sealed class LinkedItemResolver(
    ItemTypingStrategy typingStrategy,
    ContentDeserializer deserializer,
    ILogger<LinkedItemResolver>? logger = null)
{
    /// <summary>
    /// The response's one instance for a codename: the registered one, or a new one that is registered and queued for
    /// mapping. Null for an item the response's modular content does not carry.
    /// </summary>
    public object? Resolve(string codename, MappingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.CancellationToken.ThrowIfCancellationRequested();

        if (context.ModularContent is null ||
            !context.ModularContent.TryGetValue(codename, out var linkedItem))
        {
            if (logger is not null)
            {
                LoggerMessages.LinkedItemNotFound(logger, codename);
            }
            return null;
        }

        // Asked only once the response is known to carry the item: a listing without depth leaves a link to another
        // of its items unresolved, like any other link.
        if (context.Items.TryGetValue(codename, out var known))
            return known;

        var modelType = typingStrategy.ResolveModelType(ContentItemJsonHelper.ExtractContentType(linkedItem));
        var contentItem = deserializer.Deserialize(linkedItem, modelType);

        context.Items.Add(codename, contentItem);
        context.Pending.Enqueue(contentItem);
        return contentItem;
    }
}
