using System.Text.Json.Serialization;

namespace Kontent.Ai.Delivery.ContentItems;

/// <inheritdoc cref="IContentItem{TModel}" />
/// <remarks>
/// ContentItem implements <see cref="IEmbeddedContent{TModel}"/> which allows it to be used
/// directly in rich text blocks without a wrapper class.
/// The JSON names are for applications that serialize a result; the SDK does not read items through them.
/// </remarks>
internal sealed record ContentItem<TModel> : IEmbeddedContent<TModel>
{
    [JsonPropertyName("system")]
    public required ContentItemSystemAttributes System { get; init; }

    [JsonPropertyName("elements")]
    public required TModel Elements { get; init; }

    IContentItemSystemAttributes IContentItem.System => System;
    object? IContentItem.Elements => Elements;
}
