using System.Net;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Generated;
using Kontent.Ai.Delivery.Tests.Models.ContentTypes;
using Microsoft.Extensions.DependencyInjection;

namespace Kontent.Ai.Delivery.Tests.QueryBuilders;

/// <summary>
/// The path, query and wait header each builder method puts on the wire. How filter values are escaped is covered by
/// <see cref="Filtering.FilterRequestLineTests"/>.
/// </summary>
public sealed class QueryParameterTests
{
    private const string EnvironmentId = "11111111-2222-3333-4444-555555555555";
    private const string WaitHeader = "X-KC-Wait-For-Loading-New-Content";

    private static readonly Dictionary<string, (Func<IDeliveryClient, Task> Send, string Expected)> Requests = new()
    {
        ["typed item, depth"] = (c => c.GetItem<IDynamicElements>("a").Depth(3).ExecuteAsync(), "/items/a?depth=3"),
        ["typed item, depth zero"] = (c => c.GetItem<IDynamicElements>("a").Depth(0).ExecuteAsync(), "/items/a?depth=0"),
        ["typed item, elements"] = (c => c.GetItem<IDynamicElements>("a").WithElements("title", "summary").ExecuteAsync(), "/items/a?elements=title%2Csummary"),
        ["typed item, excluded elements"] = (c => c.GetItem<IDynamicElements>("a").WithoutElements("body_copy", "metadata").ExecuteAsync(), "/items/a?excludeElements=body_copy%2Cmetadata"),
        ["typed item, combined"] = (c => c.GetItem<IDynamicElements>("a").WithLanguage("es-ES").Depth(1).WithElements("title").ExecuteAsync(), "/items/a?language=es-ES&elements=title&depth=1"),
        ["dynamic item, combined"] = (c => c.GetItem("a").WithLanguage("es-ES").WithElements("title", "body_copy").WithoutElements("body_copy").Depth(2).ExecuteAsync(), "/items/a?language=es-ES&elements=title%2Cbody_copy&excludeElements=body_copy&depth=2"),
        ["typed items, combined"] = (c => c.GetItems<IDynamicElements>().Depth(2).WithElements("title", "summary").Limit(10).Where(f => f.System("type").IsEqualTo("article")).ExecuteAsync(), "/items?elements=title%2Csummary&depth=2&limit=10&system.type%5Beq%5D=article"),
        ["dynamic items, projection and exclusion"] = (c => c.GetItems().WithElements("title", "summary").WithoutElements("summary").ExecuteAsync(), "/items?elements=title%2Csummary&excludeElements=summary"),
        // Repeated keys are ANDed by the API, so they must not collapse into one comma-joined value.
        ["same key in two Where calls"] = (c => c.GetItems<IDynamicElements>().Where(f => f.System("type").IsIn("article")).Where(f => f.System("type").IsIn("article", "blog_post")).ExecuteAsync(), "/items?system.type%5Bin%5D=article&system.type%5Bin%5D=article%2Cblog_post"),
        ["last language wins, fallback disabled"] = (c => c.GetItems().WithLanguage("en-US", LanguageFallbackMode.Disabled).WithLanguage("es-ES", LanguageFallbackMode.Disabled).ExecuteAsync(), "/items?language=es-ES&system.language%5Beq%5D=es-ES"),
        ["last language wins, fallback enabled"] = (c => c.GetItems().WithLanguage("en-US", LanguageFallbackMode.Disabled).WithLanguage("es-ES", LanguageFallbackMode.Enabled).ExecuteAsync(), "/items?language=es-ES"),
        // Items requested in es-ES that fell back to en-US.
        ["language keeps the caller's own language filter"] = (c => c.GetItems().WithLanguage("en-US", LanguageFallbackMode.Disabled).Where(f => f.System("language").IsEqualTo("en-US")).WithLanguage("es-ES").ExecuteAsync(), "/items?language=es-ES&system.language%5Beq%5D=en-US"),
        ["items, order by element"] = (c => c.GetItems<IDynamicElements>().OrderByElement("publish_date", OrderingMode.Descending).ExecuteAsync(), "/items?order=elements.publish_date%5Bdesc%5D"),
        ["items, order by system lower-cases"] = (c => c.GetItems<IDynamicElements>().OrderBySystem("Last_Modified").ExecuteAsync(), "/items?order=system.last_modified%5Basc%5D"),
        ["items, order by raw path"] = (c => c.GetItems<IDynamicElements>().OrderBy("elements.Title", OrderingMode.Descending).ExecuteAsync(), "/items?order=elements.Title%5Bdesc%5D"),
        ["dynamic items, order by element"] = (c => c.GetItems().OrderByElement("publish_date", OrderingMode.Descending).ExecuteAsync(), "/items?order=elements.publish_date%5Bdesc%5D"),
        ["feed, elements"] = (c => c.GetItemsFeed().WithElements("title", "summary").ExecuteAsync(), "/items-feed?elements=title%2Csummary"),
        ["feed, order by element"] = (c => c.GetItemsFeed<IDynamicElements>().OrderByElement("publish_date", OrderingMode.Descending).ExecuteAsync(), "/items-feed?order=elements.publish_date%5Bdesc%5D"),
        ["feed, order by system"] = (c => c.GetItemsFeed().OrderBySystem("codename", OrderingMode.Descending).ExecuteAsync(), "/items-feed?order=system.codename%5Bdesc%5D"),
        ["languages, order by system"] = (c => c.GetLanguages().OrderBySystem("codename", OrderingMode.Descending).ExecuteAsync(), "/languages?order=system.codename%5Bdesc%5D"),
        ["languages, order by raw path"] = (c => c.GetLanguages().OrderBy("system.name", OrderingMode.Ascending).ExecuteAsync(), "/languages?order=system.name%5Basc%5D"),
    };

    private static readonly Dictionary<string, Func<IDeliveryClient, bool, Task>> WaitingRequests = new()
    {
        ["typed item"] = (c, wait) => c.GetItem<IDynamicElements>("a").WaitForLoadingNewContent(wait).ExecuteAsync(),
        ["dynamic item"] = (c, wait) => c.GetItem("a").WaitForLoadingNewContent(wait).ExecuteAsync(),
        ["typed items"] = (c, wait) => c.GetItems<IDynamicElements>().WaitForLoadingNewContent(wait).ExecuteAsync(),
        ["dynamic items"] = (c, wait) => c.GetItems().WaitForLoadingNewContent(wait).ExecuteAsync(),
        ["typed feed"] = (c, wait) => c.GetItemsFeed<IDynamicElements>().WaitForLoadingNewContent(wait).ExecuteAsync(),
        ["dynamic feed"] = (c, wait) => c.GetItemsFeed().WaitForLoadingNewContent(wait).ExecuteAsync(),
        ["content element"] = (c, wait) => c.GetContentElement("article", "title").WaitForLoadingNewContent(wait).ExecuteAsync(),
    };

    public static TheoryData<string> RequestNames => [.. Requests.Keys];

    public static TheoryData<string> WaitingRequestNames => [.. WaitingRequests.Keys];

    [Theory]
    [MemberData(nameof(RequestNames))]
    public async Task Parameters_AreSentAsRecorded(string name)
    {
        var (send, expected) = Requests[name];

        var request = Assert.Single(await CaptureAsync(send));

        Assert.Equal($"/{EnvironmentId}{expected}", request.RequestUri!.PathAndQuery);
        Assert.False(request.Headers.Contains(WaitHeader));
    }

    [Theory]
    [MemberData(nameof(WaitingRequestNames))]
    public async Task WaitForLoadingNewContent_SendsTheHeaderOnlyWhenTrue(string name)
    {
        var send = WaitingRequests[name];

        var requests = await CaptureAsync(async client =>
        {
            await send(client, true);
            await send(client, false);
        });

        Assert.Equal([true, false], requests.Select(request => request.Headers.Contains(WaitHeader)));
    }

    [Fact]
    public async Task TypedItems_ExecutedTwice_SendOneTypeFilterEachTime()
    {
        var requests = await CaptureAsync(async client =>
        {
            var query = client.GetItems<Article>();
            await query.ExecuteAsync();
            await query.ExecuteAsync();
        });

        Assert.Equal(
            Enumerable.Repeat($"/{EnvironmentId}/items?system.type%5Beq%5D=article", 2),
            requests.Select(request => request.RequestUri!.PathAndQuery));
    }

    [Theory]
    [InlineData(".")]
    [InlineData("..")]
    public async Task GetItem_DotSegmentCodename_ThrowsWithoutSendingARequest(string codename)
    {
        var requests = await CaptureAsync(client =>
            Assert.ThrowsAsync<ArgumentException>(() => client.GetItem(codename).ExecuteAsync()));

        Assert.Empty(requests);
    }

    [Fact]
    public async Task OrderBy_PathWithTheOtherPrefix_Throws() =>
        await CaptureAsync(client =>
        {
            Assert.Throws<ArgumentException>(() => client.GetItems<IDynamicElements>().OrderByElement("system.codename"));
            Assert.Throws<ArgumentException>(() => client.GetItems<IDynamicElements>().OrderBySystem("elements.title"));
            return Task.CompletedTask;
        });

    private static async Task<List<HttpRequestMessage>> CaptureAsync(Func<IDeliveryClient, Task> send)
    {
        var handler = new RecordingHandler();
        var services = new ServiceCollection();
        services.AddSingleton<ITypeProvider, GeneratedTypeProvider>();
        services.AddDeliveryClient(
            new DeliveryOptions { EnvironmentId = EnvironmentId, EnableResilience = false },
            d => d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => handler));
        await using var provider = services.BuildServiceProvider();

        await send(provider.GetRequiredService<IDeliveryClient>());

        return handler.Sent;
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<HttpRequestMessage> Sent { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Sent.Add(request);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound) { RequestMessage = request });
        }
    }
}
