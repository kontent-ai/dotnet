using System.Text.Json;
using System.Text.Json.Serialization;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.ContentItems.RichText.Resolution;
using Kontent.Ai.Delivery.Generated;
using Kontent.Ai.Delivery.Tests.Models.ContentTypes;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.RichText;

/// <summary>
/// Rich text from the response body to rendered HTML: exact output, the depth limit, and parallel use.
/// </summary>
public class RichTextPipelineTests
{
    private static readonly (string Codename, string Fixture)[] Articles =
    [
        ("coffee_beverages_explained", "DeliveryClient/coffee_beverages_explained.json"),
        ("coffee_processing_techniques", "ContentLinkResolver/coffee_processing_techniques.json"),
        ("on_roasts", "DeliveryClient/on_roasts.json"),
        ("tasting_at_home", "DeliveryClient/rich_text_all_blocks.json"),
    ];

    [Fact]
    public async Task ToHtml_WithResolvers_RendersEveryKindOfBlock()
    {
        var resolver = new HtmlResolverBuilder()
            .WithContentItemLinkResolver(DefaultResolvers.UrlPatternResolver(
                new Dictionary<string, string> { ["article"] = "/articles/{urlslug}" }))
            .WithContentResolver<HostedVideo>(video => $"<video id=\"{video.Elements.VideoId}\"></video>")
            .WithContentResolver<Article>(async article => $"<aside>{await article.Elements.BodyCopy.ToHtmlAsync()}</aside>")
            .Build();

        var html = await RenderAsync(await CreateClientAsync(), "tasting_at_home", resolver);

        AssertHtml(
            """
            <h2>Tasting at home</h2>
            <p>Start with <strong>fresh</strong> &amp; <em>evenly ground</em> beans,<br>then read <a href="/articles/grind-size" data-item-id="67eeb07a-00d0-5362-8f17-e7a61dad60bb">our <strong>grind</strong> guide</a> or <a href="https://example.com/?a=1&amp;b=2" data-new-window="true" title="Café" target="_blank" rel="noopener noreferrer">this page</a>.</p>
            <figure><img src="https://assets-eu-01.kc-usercontent.com:443/860db85c-83ae-5eb8-bea7-4f29527001b0/7808284e-8787-577c-a9d2-a49580d963c5/cupping.jpg" alt="Cupping &amp; tasting" data-asset-id="8a32b686-e77b-5e04-ae4d-2fa458934925" /></figure>
            <ul>
              <li>Water
                <ol>
                  <li>94 °C</li>
                </ol>
              </li>
              <li>H<sub>2</sub>O &lt; 150 ppm</li>
            </ul>
            <table><tbody>
              <tr><td>Dose</td><td><code>18 g</code></td></tr>
            </tbody></table>
            <video id="48920310"></video>
            <aside><p>Soft water.</p></aside>
            <p><br></p>
            """,
            html);
    }

    [Fact]
    public async Task ToHtml_WithoutResolvers_NamesWhatIsMissing()
    {
        var html = await RenderAsync(await CreateClientAsync(), "tasting_at_home");

        AssertHtml(
            """
            <h2>Tasting at home</h2>
            <p>Start with <strong>fresh</strong> &amp; <em>evenly ground</em> beans,<br>then read <!-- [Kontent.ai SDK] Missing resolver for link to a content type: "article" (item ID: 67eeb07a-00d0-5362-8f17-e7a61dad60bb) --> or <a href="https://example.com/?a=1&amp;b=2" data-new-window="true" title="Café" target="_blank" rel="noopener noreferrer">this page</a>.</p>
            <figure><img src="https://assets-eu-01.kc-usercontent.com:443/860db85c-83ae-5eb8-bea7-4f29527001b0/7808284e-8787-577c-a9d2-a49580d963c5/cupping.jpg" alt="Cupping &amp; tasting" data-asset-id="8a32b686-e77b-5e04-ae4d-2fa458934925" /></figure>
            <ul>
              <li>Water
                <ol>
                  <li>94 °C</li>
                </ol>
              </li>
              <li>H<sub>2</sub>O &lt; 150 ppm</li>
            </ul>
            <table><tbody>
              <tr><td>Dose</td><td><code>18 g</code></td></tr>
            </tbody></table>
            <!-- [Kontent.ai SDK] Missing resolver for embedded content of type "hosted_video" (item: a19fb572-7c69-01d3-ac2b-6ba33988fe07, codename: na19fb572_7c69_01d3_ac2b_6ba33988fe07) -->
            <!-- [Kontent.ai SDK] Missing resolver for embedded content of type "article" (item: 537e0342-12e8-563a-89f2-ad5b9b875943, codename: water_quality) -->
            <p><br></p>
            """,
            html);
    }

    [Theory]
    [InlineData(100, 100, "leaf")]
    [InlineData(101, 101, null)]
    public async Task GetItem_TextNestedInElements_IsKeptUpToTheDepthLimit(int levels, int expectedElements, string? expectedText)
    {
        var client = CreateClient(("nested", NestedArticle(levels)));

        var result = await client.GetItem<Article>("nested").ExecuteAsync();

        Assert.True(result.IsSuccess);
        var body = result.Value.Elements.BodyCopy;
        Assert.Equal(expectedElements, body.GetBlocks<IHtmlNode>().Count());
        Assert.Equal(expectedText, body.GetBlocks<ITextNode>().SingleOrDefault()?.Text);
    }

    // Every parse of one client goes through one AngleSharp parser, which its maintainer does not call thread-safe.
    // This guards against a parse that picks up another one's state; it cannot prove there is none.
    [Fact]
    public async Task GetItem_InParallel_ParsesEachBodyAsItDoesAlone()
    {
        var alone = await RenderEachAloneAsync();

        for (var round = 0; round < 10; round++)
        {
            var client = await CreateClientAsync();
            await Parallel.ForAsync(0, 128, new ParallelOptions { MaxDegreeOfParallelism = 32 }, async (i, _) =>
            {
                var codename = Articles[i % Articles.Length].Codename;
                Assert.Equal(alone[codename], await RenderAsync(client, codename));
            });
        }
    }

    [Theory]
    [InlineData("intro", new[] { "intro" })]
    [InlineData("body", new[] { "intro", "body" })]
    public async Task GetItems_CancelledDuringHydration_StopsBeforeTheNextElementOrItem(string cancelAfter, string[] expected)
    {
        using var cancellation = new CancellationTokenSource();
        var hydration = new Hydration(cancelAfter, cancellation);
        CancellingPage.Hydration.Value = hydration;
        var client = CreateListingClient();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.GetItems<CancellingPage>().ExecuteAsync(cancellation.Token));

        Assert.Equal(expected, hydration.Mapped);
    }

    [Theory]
    [InlineData("intro", new[] { "intro" })]
    [InlineData("body", new[] { "intro", "body" })]
    public async Task GetItems_Dynamic_CancelledDuringHydration_StopsBeforeTheNextElementOrItem(string cancelAfter, string[] expected)
    {
        using var cancellation = new CancellationTokenSource();
        var hydration = new Hydration(cancelAfter, cancellation);
        CancellingPage.Hydration.Value = hydration;
        var client = CreateListingClient();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetItems().ExecuteAsync(cancellation.Token));

        Assert.Equal(expected, hydration.Mapped);
    }

    private static async Task<Dictionary<string, string>> RenderEachAloneAsync()
    {
        var client = await CreateClientAsync();
        var rendered = new Dictionary<string, string>();
        foreach (var (codename, _) in Articles)
            rendered[codename] = await RenderAsync(client, codename);
        return rendered;
    }

    private static async Task<string> RenderAsync(IDeliveryClient client, string codename, IHtmlResolver? resolver = null)
    {
        var result = await client.GetItem<Article>(codename).ExecuteAsync();
        Assert.True(result.IsSuccess);
        return await result.Value.Elements.BodyCopy.ToHtmlAsync(resolver);
    }

    // The default text resolver encodes a newline between elements as a character reference.
    private static void AssertHtml(string expected, string actual) => Assert.Equal(expected.ReplaceLineEndings("&#xA;"), actual);

    private static string NestedArticle(int levels)
    {
        var html = string.Concat(Enumerable.Repeat("<div>", levels)) + "leaf" + string.Concat(Enumerable.Repeat("</div>", levels));
        return $$"""
            {
              "item": {
                "system": {
                  "id": "11111111-1111-1111-1111-111111111111",
                  "name": "Nested",
                  "codename": "nested",
                  "language": "default",
                  "type": "article",
                  "collection": "default",
                  "last_modified": "2024-01-01T00:00:00Z",
                  "workflow": "default",
                  "workflow_step": "published"
                },
                "elements": {
                  "body_copy": {
                    "type": "rich_text",
                    "name": "Body Copy",
                    "images": {},
                    "links": {},
                    "modular_content": [],
                    "value": {{JsonSerializer.Serialize(html)}}
                  }
                }
              },
              "modular_content": {}
            }
            """;
    }

    private static IDeliveryClient CreateListingClient()
    {
        var env = Guid.NewGuid().ToString();
        var mock = new MockHttpMessageHandler();
        mock.When($"https://deliver.kontent.ai/{env}/items").Respond("application/json", JsonSerializer.Serialize(new
        {
            items = new[] { Page("first"), Page("second") },
            modular_content = new { },
            pagination = new { skip = 0, limit = 0, count = 2, next_page = "" },
        }));

        var services = new ServiceCollection();
        services.AddSingleton<ITypeProvider, CancellingPageProvider>();
        services.AddDeliveryClient(
            new DeliveryOptions { EnvironmentId = env },
            d => d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mock));
        return services.BuildServiceProvider().GetRequiredService<IDeliveryClient>();

        static object Page(string codename) => new
        {
            system = new
            {
                id = Guid.NewGuid(),
                name = codename,
                codename,
                language = "default",
                type = "page",
                collection = "default",
                last_modified = "2024-01-01T00:00:00Z",
                workflow = "default",
                workflow_step = "published",
            },
            elements = new { intro = RichText("Intro"), body = RichText("Body") },
        };

        static object RichText(string name) => new
        {
            type = "rich_text",
            name,
            images = new { },
            links = new { },
            modular_content = Array.Empty<string>(),
            value = "<p>Text</p>",
        };
    }

    private static async Task<IDeliveryClient> CreateClientAsync() =>
        CreateClient(await Task.WhenAll(Articles.Select(async article => (
            article.Codename,
            await File.ReadAllTextAsync(Path.Combine(Environment.CurrentDirectory, "Fixtures", article.Fixture))))));

    private static IDeliveryClient CreateClient(params (string Codename, string Response)[] items)
    {
        var env = Guid.NewGuid().ToString();
        var mock = new MockHttpMessageHandler();
        foreach (var (codename, response) in items)
            mock.When($"https://deliver.kontent.ai/{env}/items/{codename}").Respond("application/json", response);

        var services = new ServiceCollection();
        services.AddSingleton<ITypeProvider, GeneratedTypeProvider>();
        services.AddDeliveryClient(
            new DeliveryOptions { EnvironmentId = env },
            d => d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mock));
        return services.BuildServiceProvider().GetRequiredService<IDeliveryClient>();
    }

    private sealed class Hydration(string cancelAfter, CancellationTokenSource cancellation)
    {
        public List<string> Mapped { get; } = [];

        public void OnMapped(string element)
        {
            Mapped.Add(element);
            if (element == cancelAfter)
                cancellation.Cancel();
        }
    }

    private sealed class CancellingPage
    {
        public static readonly AsyncLocal<Hydration?> Hydration = new();

        [JsonPropertyName("intro")]
        public IRichTextContent? Intro
        {
            get;
            set
            {
                field = value;
                Hydration.Value?.OnMapped("intro");
            }
        }

        [JsonPropertyName("body")]
        public IRichTextContent? Body
        {
            get;
            set
            {
                field = value;
                Hydration.Value?.OnMapped("body");
            }
        }
    }

    private sealed class CancellingPageProvider : ITypeProvider
    {
        public Type? GetType(string contentType) => contentType == "page" ? typeof(CancellingPage) : null;

        public string? GetCodename(Type contentType) => contentType == typeof(CancellingPage) ? "page" : null;
    }
}
