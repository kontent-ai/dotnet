using Kontent.Ai.Delivery.Api.QueryParams.Items;
using Kontent.Ai.Delivery.Api.QueryParams.TaxonomyGroups;
using Kontent.Ai.Delivery.Api.QueryParams.Types;
using Kontent.Ai.Delivery.Caching;
using Kontent.Ai.Delivery.Tests.Models.ContentTypes;

namespace Kontent.Ai.Delivery.Tests.Caching;

// Whole keys are recorded: a distributed cache outlives a deployment, and a key that changes between releases
// leaves every stored entry unreachable after an upgrade.
public class CacheKeyBuilderTests
{
    // The hashes hold '_' and '-', where Base64 and its URL-safe form differ.
    private static readonly KeyValuePair<string, string>[] Filters = [new("elements.price[gt]", "10"), new("system.type[eq]", "coffee & tea")];
    private const string FiltersSegment = "filters=w-DPXS2T7SXg";

    [Fact]
    public void BuildItemKey_WithoutParameters_IsTheCodename()
        => Assert.Equal("item:hero", CacheKeyBuilder.BuildItemKey("hero", new SingleItemParams()));

    // The API applies both projections: elements=summary,title with exclude=summary returns only title.
    [Fact]
    public void BuildItemKey_HoldsEveryParameter_WithSortedProjections()
    {
        var parameters = new SingleItemParams { Language = "en-US", Depth = 2, Elements = "title,summary", ExcludeElements = "teaser,summary" };

        Assert.Equal(
            "item:hero:model=8AUrxdrrpLou:lang=en-US:depth=2:elements=summary|title:exclude=summary|teaser",
            CacheKeyBuilder.BuildItemKey("hero", parameters, typeof(Article)));
    }

    [Fact]
    public void BuildItemKey_DifferentModels_DoNotShareAKey()
        => Assert.NotEqual(
            CacheKeyBuilder.BuildItemKey("hero", new SingleItemParams(), typeof(Article)),
            CacheKeyBuilder.BuildItemKey("hero", new SingleItemParams(), typeof(Accessory)));

    [Fact]
    public void BuildItemsKey_HoldsEveryParameter()
    {
        var parameters = new ListItemsParams
        {
            Language = "en-US",
            Depth = 2,
            Skip = 0,
            Limit = 10,
            OrderBy = "system.name[asc]",
            IncludeTotalCount = true,
            Elements = "title,summary",
            ExcludeElements = "summary"
        };

        Assert.Equal(
            $"items:model=8AUrxdrrpLou:lang=en-US:depth=2:skip=0:limit=10:order=system.name[asc]:total:elements=summary|title:exclude=summary:{FiltersSegment}",
            CacheKeyBuilder.BuildItemsKey(parameters, Filters, typeof(Article)));
    }

    [Fact]
    public void BuildItemsKey_FiltersInAnotherOrder_ShareTheKey()
        => Assert.Equal($"items:{FiltersSegment}", CacheKeyBuilder.BuildItemsKey(new ListItemsParams(), [.. Filters.Reverse()]));

    [Fact]
    public void BuildItemsKey_FilterValueContainingSeparators_DoesNotCollideWithAnExtraFilter()
        => Assert.NotEqual(
            CacheKeyBuilder.BuildItemsKey(new ListItemsParams(), [new("elements.category[eq]", "news&elements.title[eq]=foo")]),
            CacheKeyBuilder.BuildItemsKey(new ListItemsParams(), [new("elements.category[eq]", "news"), new("elements.title[eq]", "foo")]));

    [Fact]
    public void BuildTypeKey_HoldsTheProjection()
        => Assert.Equal(
            "type:article:elements=codename|name",
            CacheKeyBuilder.BuildTypeKey("article", new SingleTypeParams { Elements = "name,codename" }));

    [Fact]
    public void BuildTypesKey_HoldsEveryParameter()
        => Assert.Equal(
            $"types:skip=0:limit=25:elements=codename|name:{FiltersSegment}",
            CacheKeyBuilder.BuildTypesKey(new ListTypesParams { Skip = 0, Limit = 25, Elements = "name,codename" }, Filters));

    [Fact]
    public void BuildTaxonomyKey_IsTheCodename()
        => Assert.Equal("taxonomy:personas", CacheKeyBuilder.BuildTaxonomyKey("personas"));

    [Fact]
    public void BuildTaxonomiesKey_HoldsEveryParameter()
        => Assert.Equal(
            $"taxonomies:skip=0:limit=100:{FiltersSegment}",
            CacheKeyBuilder.BuildTaxonomiesKey(new ListTaxonomyGroupsParams { Skip = 0, Limit = 100 }, Filters));

    public static TheoryData<string, string> Parameters()
    {
        var data = new TheoryData<string, string>();
        foreach (var (query, (type, _)) in KeyBuilders)
            foreach (var property in type.GetProperties())
                data.Add(query, property.Name);
        return data;
    }

    private static readonly Dictionary<string, (Type Type, Func<object, string> Build)> KeyBuilders = new()
    {
        ["item"] = (typeof(SingleItemParams), p => CacheKeyBuilder.BuildItemKey("a", (SingleItemParams)p)),
        ["items"] = (typeof(ListItemsParams), p => CacheKeyBuilder.BuildItemsKey((ListItemsParams)p, [])),
        ["type"] = (typeof(SingleTypeParams), p => CacheKeyBuilder.BuildTypeKey("a", (SingleTypeParams)p)),
        ["types"] = (typeof(ListTypesParams), p => CacheKeyBuilder.BuildTypesKey((ListTypesParams)p, [])),
        ["taxonomies"] = (typeof(ListTaxonomyGroupsParams), p => CacheKeyBuilder.BuildTaxonomiesKey((ListTaxonomyGroupsParams)p, []))
    };

    // A parameter that is sent but not in the key serves one query the cached response of another.
    [Theory]
    [MemberData(nameof(Parameters))]
    public void EveryParameterOfAQuery_ChangesItsKey(string query, string parameter)
    {
        var (type, build) = KeyBuilders[query];
        var property = type.GetProperty(parameter)!;
        var parameters = Activator.CreateInstance(type)!;
        var without = build(parameters);

        var valueType = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        property.SetValue(parameters, valueType == typeof(string) ? "x" : Convert.ChangeType(1, valueType));

        Assert.NotEqual(without, build(parameters));
    }

    // Text that spells the key's own syntax would otherwise build the key of another query.
    [Fact]
    public void KeySyntaxInAValue_IsEscaped()
    {
        Assert.Equal(
            "item:a%3Alang%3Dde%25:lang=de%3Adepth%3D3:elements=body%7Ctitle",
            CacheKeyBuilder.BuildItemKey("a:lang=de%", new SingleItemParams { Language = "de:depth=3", Elements = "body|title" }));
        Assert.Equal(
            "items:order=system.name[asc]%3Atotal",
            CacheKeyBuilder.BuildItemsKey(new ListItemsParams { OrderBy = "system.name[asc]:total" }, []));
        Assert.Equal("type:article%3Aelements%3Dname", CacheKeyBuilder.BuildTypeKey("article:elements=name", new SingleTypeParams()));
        Assert.Equal("taxonomy:a%3Ab", CacheKeyBuilder.BuildTaxonomyKey("a:b"));
    }
}
