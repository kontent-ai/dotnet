using Kontent.Ai.Delivery.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using System.Net;

namespace Kontent.Ai.Delivery.Tests.Filtering;

/// <summary>
/// The recorded path and query of every endpoint that takes filters, for values and keys that are easy to escape
/// wrongly. <see cref="Filters"/> holds what each filter expression puts on the wire, <see cref="Requests"/> where
/// each endpoint puts it, so an expected request is one <c>{filters}</c> substitution.
/// </summary>
public class FilterRequestLineTests
{
    private const string EnvironmentId = "11111111-2222-3333-4444-555555555555";

    private static readonly DateTime Date = new(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc);

    private delegate IItemsFilterBuilder Filter(IItemsFilterBuilder builder);

    private static readonly Dictionary<string, (Filter Build, string Expected)> Filters = new()
    {
        ["brackets"] = (f => f.Element("title").IsEqualTo("hello"), "elements.title%5Beq%5D=hello"),
        ["repeated key"] = (f => f.Element("tags").Contains("a").Element("tags").Contains("b"), "elements.tags%5Bcontains%5D=a&elements.tags%5Bcontains%5D=b"),
        ["interleaved keys"] = (f => f.Element("a").IsEqualTo("1").Element("b").IsEqualTo("2").Element("a").IsEqualTo("3"), "elements.a%5Beq%5D=1&elements.b%5Beq%5D=2&elements.a%5Beq%5D=3"),
        ["empty"] = (f => f.Element("title").IsEmpty(), "elements.title%5Bempty%5D="),
        ["nempty"] = (f => f.Element("title").IsNotEmpty(), "elements.title%5Bnempty%5D="),
        ["empty, then another"] = (f => f.Element("title").IsEmpty().Element("b").IsEqualTo("2"), "elements.title%5Bempty%5D=&elements.b%5Beq%5D=2"),
        ["empty string"] = (f => f.Element("title").IsEqualTo(""), "elements.title%5Beq%5D="),
        ["latin diacritics"] = (f => f.Element("title").IsEqualTo("Přílič žluťoučký kůň"), "elements.title%5Beq%5D=P%C5%99%C3%ADli%C4%8D%20%C5%BElu%C5%A5ou%C4%8Dk%C3%BD%20k%C5%AF%C5%88"),
        ["cjk"] = (f => f.Element("title").IsEqualTo("日本語"), "elements.title%5Beq%5D=%E6%97%A5%E6%9C%AC%E8%AA%9E"),
        ["surrogate pair"] = (f => f.Element("title").IsEqualTo("a\uD83D\uDE00b"), "elements.title%5Beq%5D=a%F0%9F%98%80b"),
        ["lone high surrogate"] = (f => f.Element("title").IsEqualTo("a\uD83Db"), "elements.title%5Beq%5D=a%EF%BF%BDb"),
        ["lone low surrogate"] = (f => f.Element("title").IsEqualTo("a\uDE00b"), "elements.title%5Beq%5D=a%EF%BF%BDb"),
        ["space"] = (f => f.Element("title").IsEqualTo("a b"), "elements.title%5Beq%5D=a%20b"),
        ["outer spaces"] = (f => f.Element("title").IsEqualTo(" a "), "elements.title%5Beq%5D=%20a%20"),
        // Unescaped, the API would read it as a space.
        ["plus"] = (f => f.Element("title").IsEqualTo("a+b"), "elements.title%5Beq%5D=a%2Bb"),
        ["ampersand"] = (f => f.Element("title").IsEqualTo("a&b"), "elements.title%5Beq%5D=a%26b"),
        ["percent"] = (f => f.Element("title").IsEqualTo("100%"), "elements.title%5Beq%5D=100%25"),
        // Values are taken as raw text, so one that is already encoded is encoded again.
        ["pre-encoded"] = (f => f.Element("title").IsEqualTo("a%20b"), "elements.title%5Beq%5D=a%2520b"),
        ["invalid escape"] = (f => f.Element("title").IsEqualTo("%zz"), "elements.title%5Beq%5D=%25zz"),
        ["equals sign"] = (f => f.Element("title").IsEqualTo("a=b"), "elements.title%5Beq%5D=a%3Db"),
        ["hash and question mark"] = (f => f.Element("title").IsEqualTo("a#b?c"), "elements.title%5Beq%5D=a%23b%3Fc"),
        ["slash, colon, at"] = (f => f.Element("title").IsEqualTo("a/b:c@d"), "elements.title%5Beq%5D=a%2Fb%3Ac%40d"),
        ["sub-delims"] = (f => f.Element("title").IsEqualTo("!$&'()*+,;="), "elements.title%5Beq%5D=%21%24%26%27%28%29%2A%2B%2C%3B%3D"),
        ["gen-delims"] = (f => f.Element("title").IsEqualTo(":/?#[]@"), "elements.title%5Beq%5D=%3A%2F%3F%23%5B%5D%40"),
        ["unreserved"] = (f => f.Element("title").IsEqualTo("AZaz09-._~"), "elements.title%5Beq%5D=AZaz09-._~"),
        ["other ascii"] = (f => f.Element("title").IsEqualTo("\"<>\\^`{|}"), "elements.title%5Beq%5D=%22%3C%3E%5C%5E%60%7B%7C%7D"),
        ["tab and line breaks"] = (f => f.Element("title").IsEqualTo("a\tb\nc\rd"), "elements.title%5Beq%5D=a%09b%0Ac%0Dd"),
        ["nul and del"] = (f => f.Element("title").IsEqualTo("a\0b\u007Fc"), "elements.title%5Beq%5D=a%00b%7Fc"),
        ["in"] = (f => f.Element("tags").IsIn("x", "y"), "elements.tags%5Bin%5D=x%2Cy"),
        ["in, comma in a value"] = (f => f.Element("tags").IsIn("a,b", "c"), "elements.tags%5Bin%5D=a%2Cb%2Cc"),
        ["in, space in a value"] = (f => f.Element("tags").IsIn("a b", "c d"), "elements.tags%5Bin%5D=a%20b%2Cc%20d"),
        ["nin, any, all"] = (f => f.Element("tags").IsNotIn("x", "y").Element("t").ContainsAny("p", "q").Element("u").ContainsAll("r", "s"), "elements.tags%5Bnin%5D=x%2Cy&elements.t%5Bany%5D=p%2Cq&elements.u%5Ball%5D=r%2Cs"),
        ["number range"] = (f => f.Element("price").IsWithinRange(1.5, 20), "elements.price%5Brange%5D=1.5%2C20"),
        ["date range"] = (f => f.System("last_modified").IsWithinRange(new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc), new DateTime(2025, 6, 7, 8, 9, 10, DateTimeKind.Utc)), "system.last_modified%5Brange%5D=2024-01-02T03%3A04%3A05Z%2C2025-06-07T08%3A09%3A10Z"),
        ["eq, date"] = (f => f.Element("a").IsEqualTo(Date), "elements.a%5Beq%5D=2024-01-02T03%3A04%3A05Z"),
        ["neq"] = (f => f.Element("a").IsNotEqualTo("x").Element("b").IsNotEqualTo(0).Element("c").IsNotEqualTo(Date).Element("d").IsNotEqualTo(false), "elements.a%5Bneq%5D=x&elements.b%5Bneq%5D=0&elements.c%5Bneq%5D=2024-01-02T03%3A04%3A05Z&elements.d%5Bneq%5D=false"),
        ["lt"] = (f => f.Element("a").IsLessThan("x").Element("b").IsLessThan(1.5).Element("c").IsLessThan(Date), "elements.a%5Blt%5D=x&elements.b%5Blt%5D=1.5&elements.c%5Blt%5D=2024-01-02T03%3A04%3A05Z"),
        ["lte"] = (f => f.Element("a").IsLessThanOrEqualTo("x").Element("b").IsLessThanOrEqualTo(1.5).Element("c").IsLessThanOrEqualTo(Date), "elements.a%5Blte%5D=x&elements.b%5Blte%5D=1.5&elements.c%5Blte%5D=2024-01-02T03%3A04%3A05Z"),
        ["gt"] = (f => f.Element("a").IsGreaterThan("x").Element("b").IsGreaterThan(1.5).Element("c").IsGreaterThan(Date), "elements.a%5Bgt%5D=x&elements.b%5Bgt%5D=1.5&elements.c%5Bgt%5D=2024-01-02T03%3A04%3A05Z"),
        ["gte"] = (f => f.Element("a").IsGreaterThanOrEqualTo("x").Element("b").IsGreaterThanOrEqualTo(1.5).Element("c").IsGreaterThanOrEqualTo(Date), "elements.a%5Bgte%5D=x&elements.b%5Bgte%5D=1.5&elements.c%5Bgte%5D=2024-01-02T03%3A04%3A05Z"),
        ["string range"] = (f => f.Element("a").IsWithinRange("x", "y"), "elements.a%5Brange%5D=x%2Cy"),
        ["in, numbers and dates"] = (f => f.Element("a").IsIn(1.5, 2, 3).Element("b").IsIn(Date, Date), "elements.a%5Bin%5D=1.5%2C2%2C3&elements.b%5Bin%5D=2024-01-02T03%3A04%3A05Z%2C2024-01-02T03%3A04%3A05Z"),
        ["nin, numbers and dates"] = (f => f.Element("a").IsNotIn(1.5, 2, 3).Element("b").IsNotIn(Date, Date), "elements.a%5Bnin%5D=1.5%2C2%2C3&elements.b%5Bnin%5D=2024-01-02T03%3A04%3A05Z%2C2024-01-02T03%3A04%3A05Z"),
        ["bool and number"] = (f => f.Element("flag").IsEqualTo(true).Element("price").IsEqualTo(19.99), "elements.flag%5Beq%5D=true&elements.price%5Beq%5D=19.99"),
        ["system and element"] = (f => f.System("type").IsEqualTo("article").Element("title").IsEqualTo("x"), "system.type%5Beq%5D=article&elements.title%5Beq%5D=x"),
        ["non-ascii key"] = (f => f.Element("žluťoučký").IsEqualTo("x"), "elements.%C5%BElu%C5%A5ou%C4%8Dk%C3%BD%5Beq%5D=x"),
        ["reserved characters in the key"] = (f => f.Element("a&b=c+d%e").IsEqualTo("x"), "elements.a%26b%3Dc%2Bd%25e%5Beq%5D=x"),
        ["brackets in the key"] = (f => f.Element("a[b]").IsEqualTo("x"), "elements.a%5Bb%5D%5Beq%5D=x"),
        // Lower-cased for the API and the cache keys, see FilterPath.
        ["upper-case key"] = (f => f.System("Codename").IsEqualTo("RichTextItem"), "system.codename%5Beq%5D=RichTextItem"),
        ["long value"] = (f => f.Element("title").IsEqualTo(new string('x', 300) + " " + new string('ž', 100)), $"elements.title%5Beq%5D={new string('x', 300)}%20{string.Concat(Enumerable.Repeat("%C5%BE", 100))}"),
    };

    private static readonly (Func<IDeliveryClient, Filter, Task> Send, string Expected)[] Requests =
    [
        ((c, f) => c.GetItems().Where(b => f(b)).ExecuteAsync(), "/items?{filters}"),
        ((c, f) => c.GetItems().WithLanguage("cs-CZ").WithElements("a", "b").Depth(2).Skip(3).Limit(5).OrderBy("elements.title", OrderingMode.Descending).WithTotalCount().Where(b => f(b)).ExecuteAsync(), "/items?language=cs-CZ&elements=a%2Cb&depth=2&skip=3&limit=5&order=elements.title%5Bdesc%5D&includeTotalCount=True&{filters}"),
        ((c, f) => c.GetItems().Where(b => f(b)).Limit(5).OrderBy("system.name").ExecuteAsync(), "/items?limit=5&order=system.name%5Basc%5D&{filters}"),
        ((c, f) => c.GetItems().Where(b => f(b)).WithLanguage("cs-CZ", LanguageFallbackMode.Disabled).ExecuteAsync(), "/items?language=cs-CZ&{filters}&system.language%5Beq%5D=cs-CZ"),
        ((c, f) => c.GetItemsFeed().Where(b => f(b)).ExecuteAsync(), "/items-feed?{filters}"),
        ((c, f) => c.GetItemsFeed().WithLanguage("cs-CZ").WithoutElements("a", "b").OrderBy("system.codename").Where(b => f(b)).ExecuteAsync(), "/items-feed?language=cs-CZ&excludeElements=a%2Cb&order=system.codename%5Basc%5D&{filters}"),
        ((c, f) => c.GetItemsFeed().Where(b => f(b)).ExecuteAsync("token"), "/items-feed?{filters}"),
        ((c, f) => c.GetItemUsedIn("my_item").Where(b => f(b)).ExecuteAsync(), "/items/my_item/used-in?{filters}"),
        ((c, f) => c.GetAssetUsedIn("my_asset").Where(b => f(b)).ExecuteAsync(), "/assets/my_asset/used-in?{filters}"),
    ];

    private static readonly (Func<IDeliveryClient, Task> Send, string Expected)[] OtherRequests =
    [
        (c => c.GetItems().ExecuteAsync(), "/items"),
        (c => c.GetItems().Limit(5).Skip(1).ExecuteAsync(), "/items?skip=1&limit=5"),
        (c => c.GetItems().Where(f => f).ExecuteAsync(), "/items"),
        (c => c.GetItemsFeed().ExecuteAsync(), "/items-feed"),
        (c => c.GetItem("my_item").ExecuteAsync(), "/items/my_item"),
        (c => c.GetItem("my_item").WithLanguage("cs-CZ").Depth(1).ExecuteAsync(), "/items/my_item?language=cs-CZ&depth=1"),
        (c => c.GetItemUsedIn("my_item").ExecuteAsync(), "/items/my_item/used-in"),
        (c => c.GetAssetUsedIn("my_asset").ExecuteAsync(), "/assets/my_asset/used-in"),
        (c => c.GetTypes().ExecuteAsync(), "/types"),
        (c => c.GetTypes().Where(f => f.System("codename").IsEqualTo("a b&c+d%e")).ExecuteAsync(), "/types?system.codename%5Beq%5D=a%20b%26c%2Bd%25e"),
        (c => c.GetTypes().Where(f => f.System("codename").IsIn("a,b", "c").System("codename").IsNotIn("d")).ExecuteAsync(), "/types?system.codename%5Bin%5D=a%2Cb%2Cc&system.codename%5Bnin%5D=d"),
        (c => c.GetTypes().WithElements("x", "y").Skip(1).Limit(2).Where(f => f.System("name").IsEqualTo("ž").System("codename").IsEqualTo("b").System("name").IsEqualTo("c")).ExecuteAsync(), "/types?elements=x%2Cy&skip=1&limit=2&system.name%5Beq%5D=%C5%BE&system.codename%5Beq%5D=b&system.name%5Beq%5D=c"),
        (c => c.GetTypes().Where(f => f.System("a").IsEqualTo("x").System("a").IsEqualTo(Date).System("a").IsNotEqualTo("x").System("a").IsNotEqualTo(Date).System("a").IsIn("x", "y").System("a").IsNotIn("x", "y").System("a").IsWithinRange(Date, Date).System("a").IsLessThan(Date).System("a").IsLessThanOrEqualTo(Date).System("a").IsGreaterThan(Date).System("a").IsGreaterThanOrEqualTo(Date)).ExecuteAsync(), "/types?system.a%5Beq%5D=x&system.a%5Beq%5D=2024-01-02T03%3A04%3A05Z&system.a%5Bneq%5D=x&system.a%5Bneq%5D=2024-01-02T03%3A04%3A05Z&system.a%5Bin%5D=x%2Cy&system.a%5Bnin%5D=x%2Cy&system.a%5Brange%5D=2024-01-02T03%3A04%3A05Z%2C2024-01-02T03%3A04%3A05Z&system.a%5Blt%5D=2024-01-02T03%3A04%3A05Z&system.a%5Blte%5D=2024-01-02T03%3A04%3A05Z&system.a%5Bgt%5D=2024-01-02T03%3A04%3A05Z&system.a%5Bgte%5D=2024-01-02T03%3A04%3A05Z"),
        (c => c.GetTaxonomies().ExecuteAsync(), "/taxonomies"),
        (c => c.GetTaxonomies().Where(f => f.System("a").IsEqualTo("x").System("a").IsEqualTo(Date).System("a").IsNotEqualTo("x").System("a").IsNotEqualTo(Date)).ExecuteAsync(), "/taxonomies?system.a%5Beq%5D=x&system.a%5Beq%5D=2024-01-02T03%3A04%3A05Z&system.a%5Bneq%5D=x&system.a%5Bneq%5D=2024-01-02T03%3A04%3A05Z"),
        (c => c.GetTaxonomies().Where(f => f.System("codename").IsEqualTo("a b&c+d%e")).ExecuteAsync(), "/taxonomies?system.codename%5Beq%5D=a%20b%26c%2Bd%25e"),
        (c => c.GetTaxonomies().Skip(1).Limit(2).Where(f => f.System("name").IsEqualTo("ž").System("codename").IsEqualTo("b").System("name").IsEqualTo("c")).ExecuteAsync(), "/taxonomies?skip=1&limit=2&system.name%5Beq%5D=%C5%BE&system.codename%5Beq%5D=b&system.name%5Beq%5D=c"),
    ];

    private static readonly (Func<IDeliveryClient, Filter, Task> Send, string Expected)[] RetriedRequests =
    [
        ((c, f) => c.GetItems().Limit(5).OrderBy("system.name").Where(b => f(b)).ExecuteAsync(), "/items?limit=5&order=system.name%5Basc%5D&{filters}"),
        ((c, f) => c.GetItemsFeed().OrderBy("system.name").Where(b => f(b)).ExecuteAsync(), "/items-feed?order=system.name%5Basc%5D&{filters}"),
        ((c, f) => c.GetItemUsedIn("my_item").Where(b => f(b)).ExecuteAsync(), "/items/my_item/used-in?{filters}"),
    ];

    public static TheoryData<string> FilterNames => [.. Filters.Keys];

    [Theory]
    [MemberData(nameof(FilterNames))]
    public async Task Filter_IsSentAsRecorded_ByEveryItemsEndpoint(string name)
    {
        var (filter, query) = Filters[name];

        var sent = await CaptureAsync(Requests.Select(r => (Func<IDeliveryClient, Task>)(c => r.Send(c, filter))), failFirstAttempt: false);

        Assert.Equal(Requests.Select(r => Expected(r.Expected, query)), sent);
    }

    [Fact]
    public async Task TypesTaxonomiesAndUnfilteredRequests_AreSentAsRecorded()
    {
        var sent = await CaptureAsync(OtherRequests.Select(r => r.Send), failFirstAttempt: false);

        Assert.Equal(OtherRequests.Select(r => Expected(r.Expected, "")), sent);
    }

    [Theory]
    [InlineData("interleaved keys")]
    [InlineData("empty")]
    [InlineData("latin diacritics")]
    [InlineData("sub-delims")]
    public async Task Filter_IsSentAsRecorded_OnTheRetryToo(string name)
    {
        var (filter, query) = Filters[name];

        var sent = await CaptureAsync(RetriedRequests.Select(r => (Func<IDeliveryClient, Task>)(c => r.Send(c, filter))), failFirstAttempt: true);

        Assert.Equal(RetriedRequests.SelectMany(r => Enumerable.Repeat(Expected(r.Expected, query), 2)), sent);
    }

    private static string Expected(string template, string filters) => $"/{EnvironmentId}{template.Replace("{filters}", filters)}";

    private static async Task<List<string>> CaptureAsync(IEnumerable<Func<IDeliveryClient, Task>> requests, bool failFirstAttempt)
    {
        var handler = new RecordingHandler(failFirstAttempt);
        var services = new ServiceCollection();
        services.AddDeliveryClient(new DeliveryOptions { EnvironmentId = EnvironmentId, EnableResilience = failFirstAttempt }, d =>
        {
            d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => handler);
            d.TuneRetry(retry => retry.Delay = TimeSpan.FromMilliseconds(1));
        });
        await using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IDeliveryClient>();

        foreach (var send in requests)
        {
            await send(client);
        }

        return handler.Sent;
    }

    /// <summary>
    /// Records every attempt and answers 404, which is not retried, or 503 to each odd attempt when
    /// <paramref name="failFirstAttempt"/> is set.
    /// </summary>
    private sealed class RecordingHandler(bool failFirstAttempt) : HttpMessageHandler
    {
        public List<string> Sent { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Sent.Add(request.RequestUri!.PathAndQuery);

            return Task.FromResult(new HttpResponseMessage(
                failFirstAttempt && Sent.Count % 2 == 1 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.NotFound)
            {
                RequestMessage = request
            });
        }
    }
}
