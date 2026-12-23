namespace Kontent.Ai.Delivery.Api.Filtering;

/// <summary>
/// Writes filters into the query string in the order they were declared. A key may repeat: the API joins filters
/// with AND.
/// </summary>
internal sealed class FilterQueryConverter : IQueryConverter<IReadOnlyList<KeyValuePair<string, string>>>
{
    public void Flatten(
        IReadOnlyList<KeyValuePair<string, string>> value,
        string keyPrefix,
        ref GeneratedQueryStringBuilder builder,
        RefitSettings settings)
    {
        foreach (var (key, filterValue) in value)
        {
            // The DSL takes raw values, so one that is already percent-encoded is escaped again.
            builder.Add(key, filterValue, preEncoded: false);
        }
    }
}
