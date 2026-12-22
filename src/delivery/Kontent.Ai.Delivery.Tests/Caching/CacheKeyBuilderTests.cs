using Kontent.Ai.Delivery.Api.QueryParams.Items;
using Kontent.Ai.Delivery.Api.QueryParams.TaxonomyGroups;
using Kontent.Ai.Delivery.Api.QueryParams.Types;
using Kontent.Ai.Delivery.Caching;
using Kontent.Ai.Delivery.Tests.Models.ContentTypes;

namespace Kontent.Ai.Delivery.Tests.Caching;

public class CacheKeyBuilderTests
{
    [Fact]
    public void BuildItemKey_WithModelType_AppendsModelDiscriminator()
    {
        var parameters = new SingleItemParams();

        var key = CacheKeyBuilder.BuildItemKey("coffee_beverages_explained", parameters, typeof(Article));

        Assert.Contains("model=", key);
    }

    [Fact]
    public void BuildItemKey_WithDifferentModelTypes_ProducesDifferentKeys()
    {
        var parameters = new SingleItemParams();

        var articleKey = CacheKeyBuilder.BuildItemKey("coffee_beverages_explained", parameters, typeof(Article));
        var accessoryKey = CacheKeyBuilder.BuildItemKey("coffee_beverages_explained", parameters, typeof(Accessory));

        Assert.NotEqual(articleKey, accessoryKey);
    }

    [Fact]
    public void BuildItemKey_WithoutModelType_DoesNotAppendModelDiscriminator()
    {
        var parameters = new SingleItemParams();

        var key = CacheKeyBuilder.BuildItemKey("coffee_beverages_explained", parameters);

        Assert.DoesNotContain("model=", key);
    }

    [Fact]
    public void BuildItemKey_WithLanguage_AppendsLanguage()
    {
        var parameters = new SingleItemParams { Language = "en-US" };

        var key = CacheKeyBuilder.BuildItemKey("hero", parameters);

        Assert.Contains("lang=en-US", key);
    }

    [Fact]
    public void BuildItemKey_WithDepth_AppendsDepth()
    {
        var parameters = new SingleItemParams { Depth = 3 };

        var key = CacheKeyBuilder.BuildItemKey("hero", parameters);

        Assert.Contains("depth=3", key);
    }

    [Fact]
    public void BuildItemKey_WithExcludeElements_AppendsExcludeProjection()
    {
        var parameters = new SingleItemParams { ExcludeElements = "body,teaser" };

        var key = CacheKeyBuilder.BuildItemKey("hero", parameters);

        Assert.Contains("exclude=", key);
        Assert.DoesNotContain("elements=", key);
    }

    [Fact]
    public void BuildItemKey_WithElementsAndExclude_KeepsBothProjections()
    {
        // The API applies both: elements=summary,title with exclude=summary returns only title.
        var both = CacheKeyBuilder.BuildItemKey("hero", new SingleItemParams { Elements = "title,summary", ExcludeElements = "summary" });

        Assert.Equal("item:hero:elements=summary|title:exclude=summary", both);
    }

    [Fact]
    public void BuildItemKey_WithOneProjection_KeyIsUnchanged()
    {
        Assert.Equal("item:hero:elements=summary|title", CacheKeyBuilder.BuildItemKey("hero", new SingleItemParams { Elements = "title,summary" }));
        Assert.Equal("item:hero:exclude=summary", CacheKeyBuilder.BuildItemKey("hero", new SingleItemParams { ExcludeElements = "summary" }));
    }

    [Fact]
    public void BuildItemsKey_WithElementsAndExclude_DoesNotShareTheElementsOnlyKey()
    {
        var elementsOnly = CacheKeyBuilder.BuildItemsKey(new ListItemsParams { Elements = "title,summary" }, []);
        var both = CacheKeyBuilder.BuildItemsKey(new ListItemsParams { Elements = "title,summary", ExcludeElements = "summary" }, []);

        Assert.Equal("items:elements=summary|title", elementsOnly);
        Assert.Equal("items:elements=summary|title:exclude=summary", both);
    }

    [Fact]
    public void BuildItemsKey_WithOrderBy_AppendsOrder()
    {
        var parameters = new ListItemsParams { OrderBy = "system.name[asc]" };

        var key = CacheKeyBuilder.BuildItemsKey(parameters, []);

        Assert.Contains("order=system.name[asc]", key);
    }

    [Fact]
    public void BuildItemsKey_WithIncludeTotalCount_AppendsTotal()
    {
        var parameters = new ListItemsParams { IncludeTotalCount = true };

        var key = CacheKeyBuilder.BuildItemsKey(parameters, []);

        Assert.Contains("total", key);
    }

    [Fact]
    public void BuildItemsKey_WithFilters_AppendsFilterHash()
    {
        var filters = new List<KeyValuePair<string, string>>
        {
            new("system.type[eq]", "article")
        };
        var parameters = new ListItemsParams();

        var key = CacheKeyBuilder.BuildItemsKey(parameters, filters);

        Assert.Contains("filters=", key);
    }

    // A distributed cache outlives a deployment: a hash that changes between releases leaves every stored
    // entry unreachable after an upgrade. The two filter hashes hold '_' and '-', where Base64 and its
    // URL-safe form differ.
    [Fact]
    public void HashedSegments_AreStableAcrossReleases()
    {
        Assert.Equal("item:hero:model=8AUrxdrrpLou", CacheKeyBuilder.BuildItemKey("hero", new SingleItemParams(), typeof(Article)));
        Assert.Equal("items:filters=uP8_bZVNhbmj", CacheKeyBuilder.BuildItemsKey(new ListItemsParams(), [new("system.type[eq]", "article0")]));
        Assert.Equal(
            "items:filters=w-DPXS2T7SXg",
            CacheKeyBuilder.BuildItemsKey(new ListItemsParams(), [new("elements.price[gt]", "10"), new("system.type[eq]", "coffee & tea")]));
    }

    [Fact]
    public void BuildItemsKey_WithFilters_IsDeterministic()
    {
        var filters = new List<KeyValuePair<string, string>>
        {
            new("system.type[eq]", "article"),
            new("elements.category[contains]", "coffee")
        };
        var parameters = new ListItemsParams();

        var key1 = CacheKeyBuilder.BuildItemsKey(parameters, filters);
        var key2 = CacheKeyBuilder.BuildItemsKey(parameters, filters);

        Assert.Equal(key1, key2);
    }

    [Fact]
    public void BuildItemsKey_FilterValueContainingSeparators_DoesNotCollideWithAnExtraFilter()
    {
        var smuggled = new List<KeyValuePair<string, string>>
        {
            new("elements.category[eq]", "news&elements.title[eq]=foo"),
            new("system.type[eq]", "article")
        };
        var genuine = new List<KeyValuePair<string, string>>
        {
            new("elements.category[eq]", "news"),
            new("elements.title[eq]", "foo"),
            new("system.type[eq]", "article")
        };
        var parameters = new ListItemsParams();

        var smuggledKey = CacheKeyBuilder.BuildItemsKey(parameters, smuggled);
        var genuineKey = CacheKeyBuilder.BuildItemsKey(parameters, genuine);

        Assert.NotEqual(smuggledKey, genuineKey);
    }

    [Fact]
    public void BuildItemsKey_WithAllParams_ProducesExpectedFormat()
    {
        var parameters = new ListItemsParams
        {
            Language = "en-US",
            Depth = 2,
            Skip = 0,
            Limit = 10,
            OrderBy = "system.name[asc]",
            IncludeTotalCount = true,
            Elements = "title,description"
        };
        var filters = new List<KeyValuePair<string, string>>
        {
            new("system.type[eq]", "article")
        };

        var key = CacheKeyBuilder.BuildItemsKey(parameters, filters);

        Assert.StartsWith("items:", key);
        Assert.Contains("lang=en-US", key);
        Assert.Contains("depth=2", key);
        Assert.Contains("skip=0", key);
        Assert.Contains("limit=10", key);
        Assert.Contains("order=system.name[asc]", key);
        Assert.Contains("total", key);
        Assert.Contains("elements=", key);
        Assert.Contains("filters=", key);
    }

    [Fact]
    public void BuildTaxonomiesKey_WithFilters_AppendsFilterHash()
    {
        var parameters = new ListTaxonomyGroupsParams { Skip = 0, Limit = 100 };
        var filters = new List<KeyValuePair<string, string>>
        {
            new("system.codename[eq]", "personas")
        };

        var key = CacheKeyBuilder.BuildTaxonomiesKey(parameters, filters);

        Assert.StartsWith("taxonomies:", key);
        Assert.Contains("filters=", key);
    }

    [Fact]
    public void BuildTypesKey_WithElements_AppendsElementProjection()
    {
        var parameters = new ListTypesParams { Elements = "codename,name" };

        var key = CacheKeyBuilder.BuildTypesKey(parameters, []);

        Assert.StartsWith("types:", key);
        Assert.Contains("elements=", key);
    }

    [Fact]
    public void BuildTaxonomyKey_ProducesExpectedFormat()
    {
        var key = CacheKeyBuilder.BuildTaxonomyKey("personas");

        Assert.Equal("taxonomy:personas", key);
    }

    [Fact]
    public void BuildTypeKey_WithElements_ProducesExpectedFormat()
    {
        var parameters = new SingleTypeParams { Elements = "codename" };

        var key = CacheKeyBuilder.BuildTypeKey("article", parameters);

        Assert.StartsWith("type:article:", key);
        Assert.Contains("elements=codename", key);
    }

    [Fact]
    public void BuildItemKey_WithValidValues_IsUnescaped()
    {
        var parameters = new SingleItemParams { Language = "en-US", Depth = 2, Elements = "title,description" };

        var key = CacheKeyBuilder.BuildItemKey("hero", parameters);

        Assert.Equal("item:hero:lang=en-US:depth=2:elements=description|title", key);
    }

    [Fact]
    public void BuildItemKey_CodenameContainingKeySyntax_DoesNotCollideWithALanguage()
    {
        var smuggledKey = CacheKeyBuilder.BuildItemKey("coffee:lang=de", new SingleItemParams());
        var genuineKey = CacheKeyBuilder.BuildItemKey("coffee", new SingleItemParams { Language = "de" });

        Assert.NotEqual(smuggledKey, genuineKey);
    }

    [Fact]
    public void BuildItemKey_LanguageContainingKeySyntax_DoesNotCollideWithADepth()
    {
        var smuggledKey = CacheKeyBuilder.BuildItemKey("coffee", new SingleItemParams { Language = "de:depth=3" });
        var genuineKey = CacheKeyBuilder.BuildItemKey("coffee", new SingleItemParams { Language = "de", Depth = 3 });

        Assert.NotEqual(smuggledKey, genuineKey);
    }

    [Fact]
    public void BuildItemKey_ElementContainingArraySeparator_DoesNotCollideWithTwoElements()
    {
        var smuggledKey = CacheKeyBuilder.BuildItemKey("coffee", new SingleItemParams { Elements = "body|title" });
        var genuineKey = CacheKeyBuilder.BuildItemKey("coffee", new SingleItemParams { Elements = "body,title" });

        Assert.NotEqual(smuggledKey, genuineKey);
    }

    [Fact]
    public void BuildItemsKey_OrderContainingKeySyntax_DoesNotCollideWithTotalCount()
    {
        var smuggledKey = CacheKeyBuilder.BuildItemsKey(new ListItemsParams { OrderBy = "system.name[asc]:total" }, []);
        var genuineKey = CacheKeyBuilder.BuildItemsKey(
            new ListItemsParams { OrderBy = "system.name[asc]", IncludeTotalCount = true }, []);

        Assert.NotEqual(smuggledKey, genuineKey);
    }

    [Fact]
    public void BuildTypeKey_CodenameContainingKeySyntax_DoesNotCollideWithAProjection()
    {
        var smuggledKey = CacheKeyBuilder.BuildTypeKey("article:elements=name", new SingleTypeParams());
        var genuineKey = CacheKeyBuilder.BuildTypeKey("article", new SingleTypeParams { Elements = "name" });

        Assert.NotEqual(smuggledKey, genuineKey);
    }
}
