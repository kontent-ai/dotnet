using Kontent.Ai.Delivery.ContentItems.RichText.Blocks;

namespace Kontent.Ai.Delivery.ContentItems.Elements;

/// <summary>What <see cref="Processing.RichTextParser"/> needs from a rich text element's JSON.</summary>
internal sealed record RichTextElementData(
    string Codename,
    string Value,
    IReadOnlyDictionary<Guid, InlineImage> Images,
    IReadOnlyDictionary<Guid, IContentLink> Links);
