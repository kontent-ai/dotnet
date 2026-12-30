using System.Text.Json;

namespace Kontent.Ai.Delivery.Abstractions;

/// <summary>
/// Represents a response from Kontent.ai Delivery API that contains a content item.
/// Not used by this version. Released 20.x versions of Kontent.Ai.Delivery implement it and can run with a newer
/// Kontent.Ai.Delivery.Abstractions, so it stays until the next major.
/// </summary>
/// <typeparam name="TModel">The type of a content item in the response.</typeparam>
internal interface IDeliveryItemResponse<out TModel>
{
    /// <summary>
    /// Gets the content item.
    /// </summary>
    IContentItem<TModel> Item { get; }

    /// <summary>
    /// Raw modular content used for resolving linked items/inline content.
    /// </summary>
    IReadOnlyDictionary<string, JsonElement> ModularContent { get; }
}
