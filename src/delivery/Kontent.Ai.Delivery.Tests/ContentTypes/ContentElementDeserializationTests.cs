using System.Text.Json;
using Kontent.Ai.Delivery.Configuration;
using Kontent.Ai.Delivery.ContentTypes.Element;

namespace Kontent.Ai.Delivery.Tests.ContentTypes;

public class ContentElementDeserializationTests
{
    private readonly JsonSerializerOptions _options = RefitSettingsProvider.CreateDefaultJsonSerializerOptions();

    [Fact]
    public void TaxonomyElement_IsReadAsItsOwnType()
    {
        var element = Read("""{ "type": "taxonomy", "name": "Product status", "codename": "product_status", "taxonomy_group": "statuses" }""");

        var taxonomy = Assert.IsType<TaxonomyElement>(element);
        Assert.Equal(("taxonomy", "Product status", "product_status"), (taxonomy.Type, taxonomy.Name, taxonomy.Codename));
        Assert.Equal("statuses", taxonomy.TaxonomyGroup);
    }

    [Fact]
    public void MultipleChoiceElement_IsReadAsItsOwnType()
    {
        var element = Read("""
            {
              "type": "multiple_choice", "name": "Video host", "codename": "video_host",
              "options": [{ "name": "YouTube", "codename": "youtube" }, { "name": "Vimeo", "codename": "vimeo" }]
            }
            """);

        var multipleChoice = Assert.IsType<MultipleChoiceElement>(element);
        Assert.Equal(("multiple_choice", "Video host", "video_host"), (multipleChoice.Type, multipleChoice.Name, multipleChoice.Codename));
        Assert.Equal([("YouTube", "youtube"), ("Vimeo", "vimeo")], multipleChoice.Options.Select(option => (option.Name, option.Codename)));
    }

    [Fact]
    public void AnyOtherElement_IsReadAsTheBaseType()
    {
        var element = Assert.IsType<ContentElement>(Read("""{ "type": "text", "name": "Title", "codename": "title" }"""));

        Assert.Equal(("text", "Title", "title"), (element.Type, element.Name, element.Codename));
    }

    // A content type lists its elements by codename, and the elements themselves do not repeat it.
    [Fact]
    public void ElementsOfAContentType_TakeTheirCodenameFromTheKey()
    {
        var elements = JsonSerializer.Deserialize<IReadOnlyDictionary<string, ContentElement>>("""
            {
              "price": { "type": "number", "name": "Price" },
              "product_status": { "type": "taxonomy", "name": "Product status", "taxonomy_group": "statuses" },
              "video_host": { "type": "multiple_choice", "name": "Video host", "options": [{ "name": "YouTube", "codename": "youtube" }] }
            }
            """, _options)!;

        Assert.Equal(["price", "product_status", "video_host"], elements.Values.Select(element => element.Codename));
        Assert.Equal(("number", "Price"), (elements["price"].Type, elements["price"].Name));
        Assert.Equal("statuses", Assert.IsType<TaxonomyElement>(elements["product_status"]).TaxonomyGroup);
        Assert.Equal("youtube", Assert.Single(Assert.IsType<MultipleChoiceElement>(elements["video_host"]).Options).Codename);
    }

    private ContentElement? Read(string json) => JsonSerializer.Deserialize<ContentElement>(json, _options);
}
