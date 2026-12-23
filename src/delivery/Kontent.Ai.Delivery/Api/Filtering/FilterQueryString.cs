namespace Kontent.Ai.Delivery.Api.Filtering;

internal static class FilterQueryString
{
    /// <summary>
    /// Renders one filter as <c>key=value</c>, with the key and the value escaped.
    /// </summary>
    internal static string RenderPair(KeyValuePair<string, string> filter)
        => $"{Uri.EscapeDataString(filter.Key)}={Uri.EscapeDataString(filter.Value)}";
}
