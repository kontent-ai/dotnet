namespace Kontent.Ai.Delivery.Abstractions;

internal interface IMultipleChoiceElement : IContentElement
{
    /// <summary>
    /// Gets the predefined options of the element.
    /// </summary>
    IReadOnlyList<IMultipleChoiceOption> Options { get; }
}
