using System.Text.Json.Serialization;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.ContentItems.Mapping;

namespace Kontent.Ai.Delivery.Tests.ContentItems.Mapping;

public sealed class PropertyMappingInfoTests
{
    [Fact]
    public void CreateMappings_MapsEveryPropertyExceptIgnoredOnes()
    {
        var mappings = PropertyMappingInfo.CreateMappings(typeof(TestModel));

        Assert.Equal(["count", "description", "items", "title"], mappings.Select(m => m.ElementCodename).Order());
    }

    [Fact]
    public void SetValue_SetsPropertyValue()
    {
        var mappings = PropertyMappingInfo.CreateMappings(typeof(TestModel));
        var titleMapping = Assert.Single(mappings, m => m.ElementCodename == "title");

        var model = new TestModel();
        titleMapping.SetValue(model, "Test Title");

        Assert.Equal("Test Title", model.Title);
    }

    [Fact]
    public void CreateMappings_AssignsExpectedMapKind()
    {
        var mappings = PropertyMappingInfo.CreateMappings(typeof(MapKindModel))
            .ToDictionary(m => m.ElementCodename, m => m.MapKind);

        Assert.Equal(ElementMappingKind.Simple, mappings["title"]);
        Assert.Equal(ElementMappingKind.RichText, mappings["body_copy"]);
        Assert.Equal(ElementMappingKind.Assets, mappings["teaser_image"]);
        Assert.Equal(ElementMappingKind.Taxonomy, mappings["personas"]);
        Assert.Equal(ElementMappingKind.DateTime, mappings["publish_date"]);
        Assert.Equal(ElementMappingKind.LinkedItems, mappings["related_articles"]);
    }

    private class TestModel
    {
        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("items")]
        public IEnumerable<IEmbeddedContent>? Items { get; set; }

        [JsonPropertyName("count")]
        public int Count { get; set; }

        [JsonIgnore]
        [JsonPropertyName("ignored")]
        public string? IgnoredProperty { get; set; }
    }

    private class MapKindModel
    {
        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("body_copy")]
        public IRichTextContent? BodyCopy { get; set; }

        [JsonPropertyName("teaser_image")]
        public IEnumerable<IAsset>? TeaserImage { get; set; }

        [JsonPropertyName("personas")]
        public IEnumerable<ITaxonomyTerm>? Personas { get; set; }

        [JsonPropertyName("publish_date")]
        public IDateTimeContent? PublishDate { get; set; }

        [JsonPropertyName("related_articles")]
        public IEnumerable<IEmbeddedContent>? RelatedArticles { get; set; }
    }
}
