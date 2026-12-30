using System.Text.Json;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.ContentItems.RichText;
using Kontent.Ai.Delivery.ContentItems.RichText.Resolution;
using Kontent.Ai.Delivery.Tests.Models.ContentTypes;

namespace Kontent.Ai.Delivery.Tests.RichText;

/// <summary>
/// Which registration on <see cref="HtmlResolverBuilder"/> renders a block, and what it is given.
/// </summary>
public class HtmlResolverTests
{
    private const string LinkedItemId = "80c7074b-3da1-4e1d-882b-c5716ebb4d25";

    private static readonly EmbeddedBlock<Article> EmbeddedArticle = new("article", new Article { Title = "Typed title" });
    private static readonly EmbeddedBlock<Tweet> EmbeddedTweet = new("tweet", new Tweet());

    private static readonly Dictionary<string, Action<HtmlResolverBuilder>> ContentRegistrations = new()
    {
        ["codename"] = b => b.WithContentResolver("article", c => Render(c)),
        ["codename, async"] = b => b.WithContentResolver("article", c => RenderLaterAsync(c)),
        ["codename dictionary"] = b => b.WithContentResolvers(new Dictionary<string, Func<IEmbeddedContent, string>> { ["article"] = Render }),
        ["codename tuples, last wins"] = b => b.WithContentResolvers(("article", _ => "first"), ("article", Render)),
        ["codename, last call wins"] = b => b.WithContentResolver("article", _ => "first").WithContentResolvers(("article", Render)),
        ["model"] = b => b.WithContentResolver<Article>(c => Render(c)),
        ["model, async"] = b => b.WithContentResolver<Article>(c => RenderLaterAsync(c)),
        ["model dictionary"] = b => b.WithContentResolvers(new Dictionary<Type, Func<IEmbeddedContent, string>> { [typeof(Article)] = Render }),
        ["model tuples, last wins"] = b => b.WithContentResolvers((typeof(Article), _ => "first"), (typeof(Article), Render)),
        ["fallback"] = b => b.WithFallbackContentResolver(c => Render(c)),
        ["fallback, async"] = b => b.WithFallbackContentResolver(c => RenderLaterAsync(c)),
    };

    private static readonly Dictionary<string, Action<HtmlResolverBuilder>> LinkRegistrations = new()
    {
        ["any type"] = b => b.WithContentItemLinkResolver(RenderLinkAsync),
        ["type"] = b => b.WithContentItemLinkResolver("coffee", RenderLinkAsync),
        ["type dictionary"] = b => b.WithContentItemLinkResolvers(new Dictionary<string, BlockResolver<IContentItemLink>> { ["coffee"] = RenderLinkAsync }),
        ["type tuples"] = b => b.WithContentItemLinkResolvers(("coffee", RenderLinkAsync)),
        ["type before any type"] = b => b
            .WithContentItemLinkResolver("coffee", RenderLinkAsync)
            .WithContentItemLinkResolver((_, _) => ValueTask.FromResult("any type")),
    };

    public static TheoryData<string> ContentRegistrationNames => new(ContentRegistrations.Keys);

    public static TheoryData<string> LinkRegistrationNames => new(LinkRegistrations.Keys);

    [Theory]
    [MemberData(nameof(ContentRegistrationNames))]
    public async Task EmbeddedContent_IsRenderedByTheRegisteredResolver(string registration)
    {
        var builder = new HtmlResolverBuilder();
        ContentRegistrations[registration](builder);

        Assert.Equal("[embedded_article]", await new RichTextContent([EmbeddedArticle]).ToHtmlAsync(builder.Build()));
    }

    [Fact]
    public async Task EmbeddedContent_ModelBeatsCodenameBeatsFallback()
    {
        var richText = new RichTextContent([EmbeddedArticle, EmbeddedTweet, new EmbeddedBlock<HostedVideo>("hosted_video", new HostedVideo())]);
        var resolver = new HtmlResolverBuilder()
            .WithFallbackContentResolver(content => $"fallback:{content.System.Type} ")
            .WithContentResolver("tweet", _ => "codename:tweet ")
            .WithContentResolver<Article>(article => $"model:{article.Elements.Title} ")
            .WithContentResolver("article", _ => "codename:article ")
            .Build();

        Assert.Equal("model:Typed title codename:tweet fallback:hosted_video ", await richText.ToHtmlAsync(resolver));
    }

    [Theory]
    [MemberData(nameof(LinkRegistrationNames))]
    public async Task ContentItemLink_IsRenderedByTheRegisteredResolver(string registration)
    {
        var builder = new HtmlResolverBuilder();
        LinkRegistrations[registration](builder);

        Assert.Equal("<p><a href=\"/kenya-aa\">our <strong>best</strong></a></p>", await RenderLinkAsync(builder, hasMetadata: true));
    }

    [Theory]
    [InlineData("/{type}/{codename}/{urlslug}/{id}", "/other", true, $"/coffee/kenya/kenya-aa/{LinkedItemId}")]
    [InlineData(null, "/other/{urlslug}", true, "/other/kenya-aa")]
    [InlineData("/coffee", "/other/{codename}{id}", false, $"/other/{LinkedItemId}")]
    [InlineData(null, null, true, $"/content/{LinkedItemId}")]
    public async Task UrlPatternResolver_FillsThePatternOfTheTypeOrTheFallback(
        string? coffeePattern, string? fallbackPattern, bool hasMetadata, string expectedUrl)
    {
        Dictionary<string, string> patterns = coffeePattern is null ? [] : new() { ["coffee"] = coffeePattern };
        var builder = new HtmlResolverBuilder()
            .WithContentItemLinkResolver(DefaultResolvers.UrlPatternResolver(patterns, fallbackPattern));

        Assert.Equal(
            $"<p><a href=\"{expectedUrl}\" data-item-id=\"{LinkedItemId}\">our <strong>best</strong></a></p>",
            await RenderLinkAsync(builder, hasMetadata));
    }

    [Fact]
    public async Task ContentItemLink_WithoutMetadataOrResolver_IsReportedAsUnknown() =>
        Assert.Equal(
            $"<p><!-- [Kontent.ai SDK] Missing resolver for link to a content type: \"unknown\" (item ID: {LinkedItemId}) --></p>",
            await RenderLinkAsync(new HtmlResolverBuilder().ThrowOnMissingResolver(false), hasMetadata: false));

    [Fact]
    public async Task ThrowOnMissingResolver_ThrowsForLinksAndEmbeddedContent()
    {
        // Called mid-chain, so it has to exist on the interface that the With* methods return.
        var builder = new HtmlResolverBuilder()
            .WithTextNodeResolver((text, _) => ValueTask.FromResult(text.Text))
            .ThrowOnMissingResolver()
            .WithHtmlNodeResolver("p", (node, resolveChildren) => resolveChildren(node.Children));

        await Assert.ThrowsAsync<InvalidOperationException>(() => RenderLinkAsync(builder, hasMetadata: true));
        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => await new RichTextContent([EmbeddedArticle]).ToHtmlAsync(builder.Build()));
    }

    [Theory]
    [InlineData("h3")]
    [InlineData("H3")]
    public async Task HtmlNodeResolver_ByTag_MatchesInAnyCaseAndLeavesOtherTags(string tagName)
    {
        var resolver = new HtmlResolverBuilder()
            .WithHtmlNodeResolver(tagName, async (node, resolveChildren) => $"<h2>{await resolveChildren(node.Children)}</h2>")
            .Build();

        Assert.Equal("<h2>Light <em>roasts</em></h2><p>Text</p>", await RenderAsync("<h3>Light <em>roasts</em></h3><p>Text</p>", resolver));
    }

    [Theory]
    [InlineData("<p data-kind=\"note\">x</p>", null, true)]
    [InlineData("<p data-kind=\"\">x</p>", null, true)]
    [InlineData("<p>x</p>", null, false)]
    [InlineData("<p data-kind=\"NOTE\">x</p>", "note", true)]
    [InlineData("<p data-kind=\"notes\">x</p>", "note", false)]
    [InlineData("<p>x</p>", "note", false)]
    public async Task HtmlNodeResolverForAttribute_MatchesByPresenceOrValue(string value, string? attributeValue, bool matches)
    {
        var resolver = new HtmlResolverBuilder()
            .WithHtmlNodeResolverForAttribute("data-kind", attributeValue, (_, _) => ValueTask.FromResult("attribute"))
            .WithHtmlElementResolver((_, _) => ValueTask.FromResult("default"))
            .Build();

        Assert.Equal(matches ? "attribute" : "default", await RenderAsync(value, resolver));
    }

    [Theory]
    [InlineData("tag", "tag")]
    [InlineData("tag", "predicate")]
    [InlineData("predicate", "tag")]
    [InlineData("tag", "attribute")]
    [InlineData("attribute", "tag")]
    public async Task HtmlNodeResolvers_FirstRegisteredMatchWins(string first, string second)
    {
        var builder = new HtmlResolverBuilder();
        Register(first, "first");
        Register(second, "second");

        Assert.Equal("first", await RenderAsync("<p data-kind=\"note\">x</p>", builder.Build()));

        void Register(string kind, string output)
        {
            BlockResolver<IHtmlNode> resolver = (_, _) => ValueTask.FromResult(output);
            _ = kind switch
            {
                "tag" => builder.WithHtmlNodeResolver("p", resolver),
                "predicate" => builder.WithHtmlNodeResolver(node => node.TagName == "p", resolver),
                _ => builder.WithHtmlNodeResolverForAttribute("data-kind", "note", resolver),
            };
        }
    }

    [Fact]
    public async Task TextNodeResolver_ReplacesTheTextAtEveryLevel()
    {
        var resolver = new HtmlResolverBuilder()
            .WithTextNodeResolver((text, _) => ValueTask.FromResult(text.Text.Replace("roast", "roast ☕")))
            .Build();

        Assert.Equal("<p>A roast ☕ or <em>two roast ☕s</em></p>", await RenderAsync("<p>A roast or <em>two roasts</em></p>", resolver));
    }

    [Fact]
    public async Task InlineImageResolver_ReplacesTheDefaultFigure()
    {
        const string ImageId = "11111111-1111-1111-1111-111111111111";
        var richText = await JsonSerializer.SerializeToElement(new
        {
            type = "rich_text",
            value = $"<figure><img src=\"x\" data-asset-id=\"{ImageId}\"></figure>",
            images = new Dictionary<string, object> { [ImageId] = new { image_id = ImageId, url = "https://example.com/1.jpg" } },
        }).ParseRichTextAsync();
        var resolver = new HtmlResolverBuilder()
            .WithInlineImageResolver((image, _) => ValueTask.FromResult($"<img src=\"{image.Url}\">"))
            .Build();

        Assert.Equal("<img src=\"https://example.com/1.jpg\">", await richText!.ToHtmlAsync(resolver));
    }

    private static string Render(IEmbeddedContent content) => $"[{content.System.Codename}]";

    private static async ValueTask<string> RenderLaterAsync(IEmbeddedContent content)
    {
        await Task.Yield();
        return Render(content);
    }

    private static async ValueTask<string> RenderLinkAsync(
        IContentItemLink link,
        Func<IEnumerable<IRichTextBlock>, ValueTask<string>> resolveChildren) =>
        $"<a href=\"/{link.Metadata?.UrlSlug}\">{await resolveChildren(link.Children)}</a>";

    private static async Task<string> RenderLinkAsync(IHtmlResolverBuilder builder, bool hasMetadata)
    {
        var links = new Dictionary<string, object>();
        if (hasMetadata)
            links[LinkedItemId] = new { codename = "kenya", type = "coffee", url_slug = "kenya-aa" };

        var richText = await JsonSerializer.SerializeToElement(new
        {
            type = "rich_text",
            value = $"<p><a data-item-id=\"{LinkedItemId}\" href=\"\">our <strong>best</strong></a></p>",
            links,
        }).ParseRichTextAsync();
        return await richText!.ToHtmlAsync(builder.Build());
    }

    private static async Task<string> RenderAsync(string value, IHtmlResolver resolver)
    {
        var richText = await JsonSerializer.SerializeToElement(new { type = "rich_text", value }).ParseRichTextAsync();
        return await richText!.ToHtmlAsync(resolver);
    }

    // Not the SDK's own ContentItem<T>: dispatch goes by the interface, not by the class that implements it.
    private sealed class EmbeddedBlock<T>(string type, T elements) : IEmbeddedContent<T>
    {
        public IContentItemSystemAttributes System { get; } = new SystemAttributes(type);

        public T Elements { get; } = elements;

        object? IContentItem.Elements => Elements;
    }

    private sealed class SystemAttributes(string type) : IContentItemSystemAttributes
    {
        public string Codename => $"embedded_{type}";
        public Guid Id => Guid.Parse("11111111-1111-1111-1111-111111111111");
        public string Name => "Embedded item";
        public DateTime LastModified => new(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public string Language => "en-US";
        public string Type => type;
        [Obsolete("Sitemap locations are deprecated in Kontent.ai responses.")]
        public IReadOnlyList<string>? SitemapLocation => null;
        public string Collection => "default";
        public string? Workflow => "default";
        public string? WorkflowStep => "published";
    }
}
