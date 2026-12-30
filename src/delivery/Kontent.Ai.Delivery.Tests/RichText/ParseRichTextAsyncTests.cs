using System.Text.Json;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.ContentItems.RichText.Resolution;

namespace Kontent.Ai.Delivery.Tests.RichText;

/// <summary>
/// Parsing of rich text, through the entry point for dynamic content items. Typed mapping uses the same parser.
/// </summary>
public class ParseRichTextAsyncTests
{
    private const string ImageId = "11111111-1111-1111-1111-111111111111";
    private const string OtherImageId = "22222222-2222-2222-2222-222222222222";
    private const string LinkedItemId = "80c7074b-3da1-4e1d-882b-c5716ebb4d25";

    [Theory]
    [InlineData("<h1>H1</h1><h2>H2</h2><h3>H3 with <strong>bold</strong></h3>")]
    [InlineData("<ul><li>Item 1</li><li>Item 2<ol><li>Nested</li></ol></li></ul>")]
    [InlineData("<table><tbody><tr><td>Cell 1</td><td>Cell 2</td></tr><tr><td colspan=\"2\">Spanning cell</td></tr></tbody></table>")]
    [InlineData("<p>Line 1<br>Line 2</p>")]
    [InlineData("<p>Before</p><p></p><p>After</p>")]
    [InlineData("<p><strong>Bold</strong> <em>italic</em> and <code>code</code></p>")]
    [InlineData("<p>See <a href=\"https://assets.kontent.ai/env/uuid/file.pdf\" data-asset-id=\"00000000-0000-0000-0000-000000000001\">the file</a> <strong>here</strong>.</p>")]
    [InlineData("<p><a href=\"https://assets.kontent.ai/env/uuid/file.txt\" data-asset-id=\"00000000-0000-0000-0000-000000000001\"><strong>.txt</strong> </a>or</p>")]
    [InlineData("<p>&lt;template&gt; 5 &lt; 10 &amp; 10 &gt; 5 &quot;Hello&quot;</p>")]
    [InlineData("<p data-label=\"A &amp; B\">content</p>")]
    public async Task ToHtmlAsync_ReturnsTheParsedHtmlUnchanged(string html) =>
        Assert.Equal(html, await RenderAsync(RichTextElement(html)));

    // One encoder covers text and attributes: the Basic Multilingual Plane passes through, supplementary planes and
    // non-breaking spaces do not.
    [Theory]
    [InlineData("<p title=\"café 😀\">café 😀</p>", "<p title=\"café &#x1F600;\">café &#x1F600;</p>")]
    [InlineData("<p>A&nbsp;space</p>", "<p>A&#xA0;space</p>")]
    public async Task ToHtmlAsync_EscapesTextAndAttributesAlike(string html, string expected) =>
        Assert.Equal(expected, await RenderAsync(RichTextElement(html)));

    [Fact]
    public async Task ParseRichTextAsync_EmbeddedItem_OutlivesTheDocumentItCameFrom()
    {
        IRichTextContent? richText;
        using (var document = JsonDocument.Parse("""
            {
              "linked": {
                "system": {
                  "id": "80c7074b-3da1-4e1d-882b-c5716ebb4d25", "name": "Linked", "codename": "linked", "language": "default", "type": "article",
                  "collection": "default", "sitemap_locations": [], "last_modified": "2026-12-01T10:00:00Z", "workflow": "default", "workflow_step": "published"
                },
                "elements": { "title": { "type": "text", "name": "Title", "value": "Still here" } }
              }
            }
            """))
        {
            var modularContent = document.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
            richText = await RichTextElement("<object type=\"application/kenticocloud\" data-type=\"item\" data-rel=\"link\" data-codename=\"linked\"></object>")
                .ParseRichTextAsync(modularContent);
        }

        var elements = Assert.IsAssignableFrom<IDynamicElements>(Assert.Single(richText!.GetEmbeddedContent()).Elements);
        Assert.Equal("Still here", elements["title"].GetProperty("value").GetString());
    }

    [Theory]
    [InlineData("<figure><span>No image tag</span></figure>")]
    [InlineData("<figure><img data-asset-id=\"not-a-guid\"></figure>")]
    [InlineData("<figure><img data-asset-id=\"33333333-3333-3333-3333-333333333333\"></figure>")]
    [InlineData("<p><a data-item-id=\"not-a-guid\" href=\"/path\">click here</a></p>")]
    public async Task ParseRichTextAsync_UnrecognizedImageOrLink_StaysPlainHtml(string html)
    {
        var element = RichTextElement(html);

        var result = await element.ParseRichTextAsync();

        Assert.Empty(result!.GetInlineImages());
        Assert.Empty(result!.GetContentItemLinks());
        Assert.Equal(html, await RenderAsync(element));
    }

    [Fact]
    public async Task ParseRichTextAsync_InlineImages_TakeTheirOwnMetadata()
    {
        var element = RichTextElement(
            $"""<figure><img src="x" data-asset-id="{ImageId}"></figure><p>Text</p><figure><img src="x" data-asset-id="{OtherImageId}"></figure>""",
            images: new()
            {
                [ImageId] = new { image_id = ImageId, description = "Image 1", url = "https://example.com/1.jpg", width = 800, height = 600 },
                [OtherImageId] = new { image_id = OtherImageId, description = "Image 2", url = "https://example.com/2.jpg", width = 200, height = 100 },
            });

        var result = await element.ParseRichTextAsync();

        Assert.Equal(
            [
                (Guid.Parse(ImageId), "https://example.com/1.jpg", "Image 1", 800, 600),
                (Guid.Parse(OtherImageId), "https://example.com/2.jpg", "Image 2", 200, 100),
            ],
            result!.GetInlineImages().Select(image => (image.ImageId, image.Url, image.Description, image.Width, image.Height)));
    }

    [Fact]
    public async Task ParseRichTextAsync_ContentItemLink_HasMetadataAndTheRemainingAttributes()
    {
        var element = RichTextElement(
            $"""<p><a data-item-id="{LinkedItemId}" href="" class="highlighted" data-custom="foo">link</a></p>""",
            links: new() { [LinkedItemId] = new { codename = "kenya", type = "coffee", url_slug = "kenya-aa" } });

        var link = Assert.Single((await element.ParseRichTextAsync())!.GetContentItemLinks());

        Assert.Equal(Guid.Parse(LinkedItemId), link.ItemId);
        Assert.Equal(Guid.Parse(LinkedItemId), link.Metadata!.Id);
        Assert.Equal("kenya", link.Metadata.Codename);
        Assert.Equal("coffee", link.Metadata.ContentTypeCodename);
        Assert.Equal("kenya-aa", link.Metadata.UrlSlug);
        Assert.False(link.Attributes.ContainsKey("data-item-id"));
        Assert.Equal("highlighted", link.Attributes["class"]);
        Assert.Equal("foo", link.Attributes["data-custom"]);
    }

    [Fact]
    public async Task ParseRichTextAsync_EmbeddedItems_AreDynamicAndReachTheirResolvers()
    {
        var element = RichTextElement(
            """<p>Tweet:</p><object data-codename="my_tweet"></object><object data-codename="my_video"></object>""");
        var modularContent = new Dictionary<string, JsonElement>
        {
            ["my_video"] = Item("my_video", "hosted_video", new { }),
            ["my_tweet"] = Item("my_tweet", "tweet", new { title = new { type = "text", name = "Title", value = "My title" } }),
        };

        var result = await element.ParseRichTextAsync(modularContent);

        Assert.Equal(["my_tweet", "my_video"], result!.GetEmbeddedContent().Select(item => item.System.Codename));
        var tweet = result!.GetEmbeddedContent<IDynamicElements>().First();
        Assert.Equal("12345678-1234-1234-1234-123456789012", tweet.System.Id.ToString());
        Assert.Equal("Name of my_tweet", tweet.System.Name);
        Assert.Equal("tweet", tweet.System.Type);
        Assert.Equal("widgets", tweet.System.Collection);

        var resolver = new HtmlResolverBuilder()
            .WithContentResolver("tweet", content =>
                $"<q>{((IEmbeddedContent<IDynamicElements>)content).Elements["title"].GetProperty("value").GetString()}</q>")
            .WithContentResolver("hosted_video", _ => "<video></video>")
            .Build();
        Assert.Equal("<p>Tweet:</p><q>My title</q><video></video>", await result!.ToHtmlAsync(resolver));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("""{ "other_item": {} }""")]
    public async Task ParseRichTextAsync_EmbeddedItemNotInModularContent_IsLeftOut(string? modularContentJson)
    {
        var modularContent = modularContentJson is null
            ? null
            : JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(modularContentJson);

        var result = await RichTextElement("""<p>Before</p><object data-codename="missing_item"></object><p>After</p>""")
            .ParseRichTextAsync(modularContent);

        Assert.Equal("<p>Before</p><p>After</p>", await result!.ToHtmlAsync());
    }

    [Theory]
    [InlineData("\"not an object\"")]
    [InlineData("""{ "type": "text", "name": "Title", "value": "Hello world" }""")]
    public async Task ParseRichTextAsync_NotARichTextElement_ReturnsNull(string json) =>
        Assert.Null(await JsonSerializer.Deserialize<JsonElement>(json).ParseRichTextAsync());

    [Fact]
    public async Task ParseRichTextAsync_EmptyValue_ReturnsEmptyContent()
    {
        var result = await RichTextElement("").ParseRichTextAsync();

        Assert.NotNull(result);
        Assert.Empty(result);
    }

    [Theory]
    [InlineData(100, 100, "leaf")]
    [InlineData(101, 101, null)]
    public async Task ParseRichTextAsync_TextNestedInElements_IsKeptUpToTheDepthLimit(int levels, int expectedElements, string? expectedText)
    {
        var html = string.Concat(Enumerable.Repeat("<div>", levels)) + "leaf" + string.Concat(Enumerable.Repeat("</div>", levels));

        var result = await RichTextElement(html).ParseRichTextAsync();

        Assert.NotNull(result);
        Assert.Equal(expectedElements, result.GetBlocks<IHtmlNode>().Count());
        Assert.Equal(expectedText, result.GetBlocks<ITextNode>().SingleOrDefault()?.Text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<p>Text</p>")]
    public async Task ParseRichTextAsync_CancelledBeforeTheCall_ThrowsWhenAwaited(string html)
    {
        var parsing = RichTextElement(html).ParseRichTextAsync(cancellationToken: new CancellationToken(canceled: true)).AsTask();

        await Assert.ThrowsAsync<OperationCanceledException>(() => parsing);
    }

    [Fact]
    public async Task ParseRichTextAsync_EmbeddedObjectWithoutCodename_ThrowsWhenAwaited()
    {
        var parsing = RichTextElement("<object></object>").ParseRichTextAsync().AsTask();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => parsing);
        Assert.Contains("data-codename", exception.Message);
    }

    [Fact]
    public async Task ParseRichTextAsync_CancelledBetweenBlocks_Throws()
    {
        using var cancellation = new CancellationTokenSource();
        var cancelOnLookup = false;
        var modularContent = new Dictionary<string, JsonElement>(EqualityComparer<string>.Create(
            string.Equals,
            codename =>
            {
                if (cancelOnLookup)
                    cancellation.Cancel();
                return StringComparer.Ordinal.GetHashCode(codename);
            }))
        {
            ["other"] = default,
        };
        cancelOnLookup = true;

        var parsing = RichTextElement("<object data-codename=\"missing\"></object><p>Text</p>")
            .ParseRichTextAsync(modularContent, cancellation.Token).AsTask();

        await Assert.ThrowsAsync<OperationCanceledException>(() => parsing);
    }

    // The method shares one static parser between all callers in the process.
    [Fact]
    public async Task ParseRichTextAsync_InParallel_ParsesEachValueAsItDoesAlone()
    {
        var elements = Enumerable.Range(1, 32)
            .Select(i => RichTextElement(string.Concat(Enumerable.Repeat($"<ul><li>Item {i} <strong>of <em>many</em></strong></li></ul><p>Text {i}<br></p>", i))))
            .ToArray();
        var alone = new List<string>();
        foreach (var element in elements)
            alone.Add(await RenderAsync(element));

        await Parallel.ForAsync(0, 4000, new ParallelOptions { MaxDegreeOfParallelism = 32 }, async (i, _) =>
            Assert.Equal(alone[i % elements.Length], await RenderAsync(elements[i % elements.Length])));
    }

    private static async Task<string> RenderAsync(JsonElement element) => await (await element.ParseRichTextAsync())!.ToHtmlAsync();

    private static JsonElement RichTextElement(
        string html,
        Dictionary<string, object>? images = null,
        Dictionary<string, object>? links = null) => JsonSerializer.SerializeToElement(new
        {
            type = "rich_text",
            name = "Body",
            value = html,
            images = images ?? [],
            links = links ?? [],
            modular_content = Array.Empty<string>(),
        });

    private static JsonElement Item(string codename, string type, object elements) => JsonSerializer.SerializeToElement(new
    {
        system = new
        {
            id = "12345678-1234-1234-1234-123456789012",
            name = $"Name of {codename}",
            codename,
            language = "default",
            type,
            collection = "widgets",
            last_modified = "2024-01-01T00:00:00Z",
            workflow = "default",
            workflow_step = "published",
        },
        elements,
    });
}
