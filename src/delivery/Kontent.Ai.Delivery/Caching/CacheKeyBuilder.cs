using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using Kontent.Ai.Delivery.Api.Filtering;

namespace Kontent.Ai.Delivery.Caching;

/// <summary>
/// Builds cache keys from query parameters: the query type and codename, then every parameter that is set.
/// </summary>
/// <remarks>
/// The order of filters and of element codenames does not matter. The model type and the filters are hashed, the
/// rest is readable, for example <c>item:hero:lang=en-US:depth=2:elements=description|title</c>.
/// </remarks>
internal static class CacheKeyBuilder
{
    private const char Separator = ':';
    private const char ArraySeparator = '|';

    // The key's separators and '=', plus '%' so an escape cannot be forged.
    private static readonly SearchValues<char> KeySyntax = SearchValues.Create("%:=|");

    /// <summary>
    /// Builds cache key for single item query.
    /// </summary>
    /// <param name="codename">The item codename.</param>
    /// <param name="parameters">The query parameters.</param>
    /// <param name="modelType">
    /// Set when hydrated objects are cached, so that models do not share an entry.
    /// </param>
    public static string BuildItemKey(string codename, SingleItemParams parameters, Type? modelType = null)
    {
        var builder = new StringBuilder(128);
        builder.Append("item").Append(Separator);
        builder.Append(Escape(codename)).Append(Separator);

        AppendModelDiscriminator(builder, modelType);
        AppendLanguage(builder, parameters.Language);
        AppendDepth(builder, parameters.Depth);
        AppendElementProjection(builder, parameters.Elements, parameters.ExcludeElements);

        return TrimTrailingSeparator(builder);
    }

    /// <summary>
    /// Builds cache key for list items query.
    /// </summary>
    /// <param name="parameters">The query parameters.</param>
    /// <param name="filters">The filters of the query. A key may repeat.</param>
    /// <param name="modelType">
    /// Set when hydrated objects are cached, so that models do not share an entry.
    /// </param>
    public static string BuildItemsKey(
        ListItemsParams parameters,
        IReadOnlyList<KeyValuePair<string, string>> filters,
        Type? modelType = null)
    {
        var builder = new StringBuilder(256);
        builder.Append("items").Append(Separator);

        AppendModelDiscriminator(builder, modelType);
        AppendLanguage(builder, parameters.Language);
        AppendDepth(builder, parameters.Depth);
        AppendPagination(builder, parameters.Skip, parameters.Limit);
        AppendOrderBy(builder, parameters.OrderBy);
        AppendIncludeTotalCount(builder, parameters.IncludeTotalCount);
        AppendElementProjection(builder, parameters.Elements, parameters.ExcludeElements);
        AppendFilters(builder, filters);

        return TrimTrailingSeparator(builder);
    }

    /// <summary>
    /// Builds cache key for types query.
    /// </summary>
    /// <param name="parameters">The query parameters.</param>
    /// <param name="filters">The filters of the query. A key may repeat.</param>
    public static string BuildTypesKey(ListTypesParams parameters, IReadOnlyList<KeyValuePair<string, string>> filters)
    {
        var builder = new StringBuilder(128);
        builder.Append("types").Append(Separator);

        AppendPagination(builder, parameters.Skip, parameters.Limit);
        AppendElementProjection(builder, parameters.Elements, excludeElements: null);
        AppendFilters(builder, filters);

        return TrimTrailingSeparator(builder);
    }

    /// <summary>
    /// Builds cache key for single type query.
    /// </summary>
    /// <param name="codename">The type codename.</param>
    /// <param name="parameters">The query parameters.</param>
    public static string BuildTypeKey(string codename, SingleTypeParams parameters)
    {
        var builder = new StringBuilder(128);
        builder.Append("type").Append(Separator);
        builder.Append(Escape(codename)).Append(Separator);

        AppendElementProjection(builder, parameters.Elements, excludeElements: null);

        return TrimTrailingSeparator(builder);
    }

    /// <summary>
    /// Builds cache key for taxonomies query.
    /// </summary>
    /// <param name="parameters">The query parameters.</param>
    /// <param name="filters">The filters of the query. A key may repeat.</param>
    public static string BuildTaxonomiesKey(ListTaxonomyGroupsParams parameters, IReadOnlyList<KeyValuePair<string, string>> filters)
    {
        var builder = new StringBuilder(128);
        builder.Append("taxonomies").Append(Separator);

        AppendPagination(builder, parameters.Skip, parameters.Limit);
        AppendFilters(builder, filters);

        return TrimTrailingSeparator(builder);
    }

    /// <summary>
    /// Builds cache key for single taxonomy query.
    /// </summary>
    /// <param name="codename">The taxonomy group codename.</param>
    public static string BuildTaxonomyKey(string codename)
    {
        var builder = new StringBuilder(128);
        builder.Append("taxonomy").Append(Separator).Append(Escape(codename)).Append(Separator);
        return TrimTrailingSeparator(builder);
    }

    private static void AppendLanguage(StringBuilder builder, string? language)
    {
        if (!string.IsNullOrEmpty(language))
        {
            builder.Append("lang=").Append(Escape(language)).Append(Separator);
        }
    }

    private static void AppendDepth(StringBuilder builder, int? depth)
    {
        if (depth.HasValue)
        {
            builder.Append("depth=").Append(depth.Value).Append(Separator);
        }
    }

    private static void AppendPagination(StringBuilder builder, int? skip, int? limit)
    {
        if (skip.HasValue)
        {
            builder.Append("skip=").Append(skip.Value).Append(Separator);
        }
        if (limit.HasValue)
        {
            builder.Append("limit=").Append(limit.Value).Append(Separator);
        }
    }

    private static void AppendOrderBy(StringBuilder builder, string? orderBy)
    {
        if (!string.IsNullOrEmpty(orderBy))
        {
            builder.Append("order=").Append(Escape(orderBy)).Append(Separator);
        }
    }

    private static void AppendIncludeTotalCount(StringBuilder builder, bool? includeTotalCount)
    {
        if (includeTotalCount == true)
        {
            builder.Append("total").Append(Separator);
        }
    }

    private static void AppendElementProjection(StringBuilder builder, string? elements, string? excludeElements)
    {
        if (!string.IsNullOrEmpty(elements))
        {
            builder.Append("elements=");
            AppendSortedCsv(builder, elements);
            builder.Append(Separator);
        }

        // The API applies both: elements=a,b with exclude=b returns only a.
        if (!string.IsNullOrEmpty(excludeElements))
        {
            builder.Append("exclude=");
            AppendSortedCsv(builder, excludeElements);
            builder.Append(Separator);
        }
    }

    private static void AppendSortedCsv(StringBuilder builder, string csv)
    {
        var sorted = csv.Split(',').Select(Escape).OrderBy(x => x, StringComparer.OrdinalIgnoreCase);
        builder.AppendJoin(ArraySeparator, sorted);
    }

    // Caller-supplied text written into the key verbatim could spell the key's own syntax - a codename of
    // "coffee:lang=de" would build the key of "coffee" in German. Percent-encoding just these characters keeps
    // every key unique and leaves valid codenames, languages and order paths, which contain none of them, as
    // they read.
    private static string Escape(string value)
        => value.AsSpan().ContainsAny(KeySyntax)
            ? string.Concat(value.Select(c => KeySyntax.Contains(c) ? Uri.HexEscape(c) : c.ToString()))
            : value;

    private static void AppendFilters(StringBuilder builder, IReadOnlyList<KeyValuePair<string, string>> filters)
    {
        if (filters is not { Count: > 0 })
            return;

        // Escaped exactly as sent: unescaped, a value holding '&' or '=' joins into the same string as a
        // query with one more filter, and the two would share an entry.
        var sortedFilters = filters
            .OrderBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase)
            .ThenBy(kvp => kvp.Value, StringComparer.Ordinal)
            .Select(FilterQueryString.RenderPair);

        var filterString = string.Join('&', sortedFilters);
        var hash = ComputeStableHash(filterString);

        builder.Append("filters=").Append(hash).Append(Separator);
    }

    private static void AppendModelDiscriminator(StringBuilder builder, Type? modelType)
    {
        if (modelType is null)
            return;

        var identifier = modelType.FullName ?? modelType.Name;
        if (string.IsNullOrWhiteSpace(identifier))
            return;

        builder.Append("model=").Append(ComputeStableHash(identifier)).Append(Separator);
    }

    private static string ComputeStableHash(string input)
    {
        Span<byte> hashBuffer = stackalloc byte[SHA256.HashSizeInBytes];
        SHA256.HashData(Encoding.UTF8.GetBytes(input), hashBuffer);

        // 9 bytes: 72 bits in 12 characters, with no padding.
        return Base64Url.EncodeToString(hashBuffer[..9]);
    }

    private static string TrimTrailingSeparator(StringBuilder builder)
    {
        if (builder.Length > 0 && builder[^1] == Separator)
        {
            builder.Length--;
        }
        return builder.ToString();
    }
}
