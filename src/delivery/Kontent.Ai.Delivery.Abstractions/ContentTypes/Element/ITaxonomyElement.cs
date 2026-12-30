namespace Kontent.Ai.Delivery.Abstractions;

internal interface ITaxonomyElement : IContentElement
{
    /// <summary>
    /// Gets the codename of the taxonomy group the element takes its terms from.
    /// </summary>
    string TaxonomyGroup { get; }
}
