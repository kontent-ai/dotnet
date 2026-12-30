using System.Net;
using System.Text;
using System.Text.Json.Serialization;
using System.Web;
using Kontent.Ai.Delivery.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Kontent.Ai.Delivery.Tests.QueryBuilders;

/// <summary>
/// Paging through the listings (skip and limit) and the feeds (continuation token), page by page and as a walk.
/// </summary>
public sealed class PaginationIntegrationTests
{
    private readonly PagedApi _api = new();

    [Theory]
    [InlineData("items")]
    [InlineData("dynamic items")]
    [InlineData("types")]
    [InlineData("taxonomies")]
    [InlineData("languages")]
    public async Task Listing_PageByPage_RepeatsTheFirstRequestWithTheNextSkip_WhenTheBuilderChangesMeanwhile(string endpoint)
    {
        var client = BuildClient();

        var received = await (endpoint switch
        {
            "items" => ReadAsync(
                client.GetItems<TestArticle>().Limit(2).Where(f => f.System("name").IsEqualTo("original")).WaitForLoadingNewContent(),
                query => query.Limit(5).Where(f => f.System("name").IsEqualTo("late")).WaitForLoadingNewContent(false),
                query => query.ExecuteAsync(), page => page.FetchNextPageAsync(), page => page.Pagination, page => page.Items.Select(i => i.Elements.Title)),
            "dynamic items" => ReadAsync(
                client.GetItems().Limit(2).Where(f => f.System("name").IsEqualTo("original")).WaitForLoadingNewContent(),
                query => query.Limit(5).Where(f => f.System("name").IsEqualTo("late")).WaitForLoadingNewContent(false),
                query => query.ExecuteAsync(), page => page.FetchNextPageAsync(), page => page.Pagination, page => page.Items.Select(ArticleTitle)),
            "types" => ReadAsync(
                client.GetTypes().Limit(2).Where(f => f.System("name").IsEqualTo("original")).WaitForLoadingNewContent(),
                query => query.Limit(5).Where(f => f.System("name").IsEqualTo("late")).WaitForLoadingNewContent(false),
                query => query.ExecuteAsync(), page => page.FetchNextPageAsync(), page => page.Pagination, page => page.Types.Select(t => t.System.Codename)),
            "taxonomies" => ReadAsync(
                client.GetTaxonomies().Limit(2).Where(f => f.System("name").IsEqualTo("original")).WaitForLoadingNewContent(),
                query => query.Limit(5).Where(f => f.System("name").IsEqualTo("late")).WaitForLoadingNewContent(false),
                query => query.ExecuteAsync(), page => page.FetchNextPageAsync(), page => page.Pagination, page => page.Taxonomies.Select(t => t.System.Codename)),
            _ => ReadAsync(
                client.GetLanguages().Limit(2).WaitForLoadingNewContent(),
                query => query.Limit(5).WaitForLoadingNewContent(false),
                query => query.ExecuteAsync(), page => page.FetchNextPageAsync(), page => page.Pagination, page => page.Languages.Select(l => l.System.Codename)),
        });

        Assert.Equal(PagedApi.Codenames, received);
        var first = _api.Requests[0].Query;
        Assert.StartsWith("limit=2", first);
        Assert.Equal(endpoint != "languages", first.Contains("system.name[eq]=original", StringComparison.Ordinal));
        Assert.Equal([first, $"skip=2&{first}", $"skip=4&{first}"], _api.Requests.Select(r => r.Query));
        Assert.All(_api.Requests, r => Assert.True(r.WaitsForNewContent));
    }

    [Theory]
    [InlineData("items-feed")]
    [InlineData("dynamic items-feed")]
    [InlineData("items-feed walk")]
    [InlineData("dynamic items-feed walk")]
    public async Task Feed_RepeatsTheFirstRequestWithTheNextToken_WhenTheBuilderChangesMeanwhile(string route)
    {
        var client = BuildClient();
        var typed = client.GetItemsFeed<TestArticle>().WithLanguage("es-ES").Where(f => f.Element("title").IsEqualTo("original"));
        var dynamic = client.GetItemsFeed().WithLanguage("es-ES").Where(f => f.Element("title").IsEqualTo("original"));
        _api.DuringRequest = () =>
        {
            typed.WithLanguage("de-DE").Where(f => f.Element("title").IsEqualTo("late")).WaitForLoadingNewContent();
            dynamic.WithLanguage("de-DE").Where(f => f.Element("title").IsEqualTo("late")).WaitForLoadingNewContent();
        };

        var received = route switch
        {
            "items-feed" => await StepAsync(typed.ExecuteAsync(), page => page.FetchNextPageAsync(), page => page.Items.Select(i => i.Elements.Title)),
            "dynamic items-feed" => await StepAsync(dynamic.ExecuteAsync(), page => page.FetchNextPageAsync(), page => page.Items.Select(ArticleTitle)),
            "items-feed walk" => await typed.EnumerateAsync().Select(i => i.Elements.Title).ToListAsync(),
            _ => await dynamic.EnumerateAsync().Select(ArticleTitle).ToListAsync(),
        };

        Assert.Equal(PagedApi.Codenames, received);
        Assert.Equal([null, "2", "4"], _api.Requests.Select(r => r.Token));
        var first = _api.Requests[0].Query;
        var expectedTypeFilters = route is "items-feed" or "items-feed walk" ? 1 : 0;
        Assert.Equal(expectedTypeFilters, first.Split('&').Count(filter => filter == "system.type[eq]=article"));
        Assert.Contains("language=es-ES", first);
        Assert.Contains("elements.title[eq]=original", first);
        Assert.All(_api.Requests, r => Assert.Equal(first, r.Query));
        Assert.All(_api.Requests, r => Assert.False(r.WaitsForNewContent));
    }

    [Fact]
    public async Task Feed_ExecuteWithAnEmptyToken_Throws()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => BuildClient().GetItemsFeed<TestArticle>().ExecuteAsync(""));

        Assert.Empty(_api.Requests);
    }

    [Theory]
    [InlineData("items")]
    [InlineData("dynamic items")]
    [InlineData("items-feed")]
    [InlineData("dynamic items-feed")]
    [InlineData("types")]
    [InlineData("taxonomies")]
    [InlineData("languages")]
    public async Task FetchNextPage_ObservesItsToken_AndReturnsNullAfterTheLastPage(string query)
    {
        var client = BuildClient();

        await (query switch
        {
            "items" => VerifyAsync(client.GetItems<TestArticle>().ExecuteAsync(), page => page.HasNextPage, (page, token) => page.FetchNextPageAsync(token)),
            "dynamic items" => VerifyAsync(client.GetItems().ExecuteAsync(), page => page.HasNextPage, (page, token) => page.FetchNextPageAsync(token)),
            "items-feed" => VerifyAsync(client.GetItemsFeed<TestArticle>().ExecuteAsync(), page => page.HasNextPage, (page, token) => page.FetchNextPageAsync(token)),
            "dynamic items-feed" => VerifyAsync(client.GetItemsFeed().ExecuteAsync(), page => page.HasNextPage, (page, token) => page.FetchNextPageAsync(token)),
            "types" => VerifyAsync(client.GetTypes().ExecuteAsync(), page => page.HasNextPage, (page, token) => page.FetchNextPageAsync(token)),
            "taxonomies" => VerifyAsync(client.GetTaxonomies().ExecuteAsync(), page => page.HasNextPage, (page, token) => page.FetchNextPageAsync(token)),
            _ => VerifyAsync(client.GetLanguages().ExecuteAsync(), page => page.HasNextPage, (page, token) => page.FetchNextPageAsync(token)),
        });

        async Task VerifyAsync<TPage>(
            Task<IDeliveryResult<TPage>> firstPage,
            Func<TPage, bool> hasNext,
            Func<TPage, CancellationToken, Task<IDeliveryResult<TPage>?>> fetchNext)
        {
            var first = await firstPage;
            Assert.True(hasNext(first.Value));

            using var cancellation = new CancellationTokenSource();
            _api.DuringRequest = cancellation.Cancel;
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fetchNext(first.Value, cancellation.Token));
            Assert.True(_api.Requests[^1].IsCancelled);

            _api.DuringRequest = () => { };
            var second = await fetchNext(first.Value, CancellationToken.None);
            Assert.True(second?.IsSuccess);
            var last = await fetchNext(second!.Value, CancellationToken.None);
            Assert.True(last?.IsSuccess);
            Assert.False(hasNext(last!.Value));
            Assert.Null(await fetchNext(last.Value, CancellationToken.None));
        }
    }

    [Fact]
    public async Task DynamicItems_FetchNextPage_CarriesDependencyKeys()
    {
        var first = await BuildClient().GetItems().Limit(2).ExecuteAsync();
        Assert.Contains("item_a", first.DependencyKeys!);

        var second = await first.Value.FetchNextPageAsync();

        Assert.Contains(DeliveryCacheDependencies.ItemsListScope, second!.DependencyKeys!);
        Assert.Contains("item_c", second.DependencyKeys!);
        Assert.DoesNotContain("item_a", second.DependencyKeys!);
    }

    [Fact]
    public async Task FetchNextPage_FailedPage_ReturnsTheFailure()
    {
        _api.FailsAfterTheFirstPage = true;
        var client = BuildClient();

        var listing = await client.GetItems<TestArticle>().Limit(2).ExecuteAsync();
        var feed = await client.GetItemsFeed<TestArticle>().ExecuteAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await listing.Value.FetchNextPageAsync())?.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await feed.Value.FetchNextPageAsync())?.StatusCode);
    }

    [Fact]
    public async Task FeedWalk_FailedPage_ThrowsAfterYieldingTheGoodPage()
    {
        _api.FailsAfterTheFirstPage = true;
        var pages = new List<DeliveryPage<IContentItem<TestArticle>>>();

        var exception = await Assert.ThrowsAsync<DeliveryRequestException>(async () =>
        {
            await foreach (var page in BuildClient().GetItemsFeed<TestArticle>().EnumerateAsync().AsPages())
            {
                pages.Add(page);
            }
        });

        Assert.Equal(["a", "b"], Assert.Single(pages).Items.Select(i => i.System.Codename));
        Assert.Equal(HttpStatusCode.BadRequest, exception.StatusCode);
    }

    [Fact]
    public async Task FeedWalk_EnumeratedAgain_RestartsWithTheBuilderAsItStands()
    {
        var query = BuildClient().GetItemsFeed().WithLanguage("es-ES");
        var walk = query.EnumerateAsync();

        var first = await walk.Select(i => i.System.Codename).ToListAsync();
        query.WithLanguage("de-DE");
        var second = await walk.Select(i => i.System.Codename).ToListAsync();

        Assert.Equal(PagedApi.Codenames, first);
        Assert.Equal(PagedApi.Codenames, second);
        Assert.Equal(
            [("language=es-ES", null), ("language=es-ES", "2"), ("language=es-ES", "4"), ("language=de-DE", null), ("language=de-DE", "2"), ("language=de-DE", "4")],
            _api.Requests.Select(r => (r.Query, r.Token)));
    }

    [Theory]
    [InlineData("4", new[] { "e" })]
    [InlineData("2", new[] { "c", "d", "e" })]
    [InlineData("", new[] { "a", "b", "c", "d", "e" })]
    public async Task AsPages_StartsFromTheGivenToken(string token, string[] expected)
    {
        var walk = BuildClient().GetItemsFeed().EnumerateAsync();

        // An earlier walk of the same enumeration must not leave its position behind.
        await walk.AsPages("4").CountAsync();
        var pages = await walk.AsPages(token).ToListAsync();

        Assert.Equal(expected, pages.SelectMany(p => p.Items).Select(i => i.System.Codename));
    }

    [Theory]
    [InlineData("items-feed")]
    [InlineData("dynamic items-feed")]
    [InlineData("item used-in")]
    [InlineData("asset used-in")]
    public async Task ExecuteAsync_WithAToken_FetchesThatPage(string query)
    {
        var client = BuildClient();

        var (codenames, next) = query switch
        {
            "items-feed" => Read((await client.GetItemsFeed<TestArticle>().ExecuteAsync("2")).Value, p => (p.Items.Select(i => i.System.Codename), p.ContinuationToken)),
            "dynamic items-feed" => Read((await client.GetItemsFeed().ExecuteAsync("2")).Value, p => (p.Items.Select(i => i.System.Codename), p.ContinuationToken)),
            "item used-in" => Read((await client.GetItemUsedIn("x").ExecuteAsync("2")).Value, p => (p.Items.Select(i => i.System.Codename), p.ContinuationToken)),
            _ => Read((await client.GetAssetUsedIn("x").ExecuteAsync("2")).Value, p => (p.Items.Select(i => i.System.Codename), p.ContinuationToken)),
        };

        Assert.Equal(["c", "d"], codenames);
        Assert.Equal("4", next);

        static (IEnumerable<string>, string?) Read<TPage>(TPage page, Func<TPage, (IEnumerable<string>, string?)> read) => read(page);
    }

    [Fact]
    public async Task Feed_EmptyContinuationHeader_EndsTheWalkAndReportsNoToken()
    {
        // If the empty header leaked through as "", a consumer following the documented
        // `ContinuationToken is not null` contract would re-request the first page forever.
        _api.SendsEmptyTokenAfterTheLastPage = true;
        var query = BuildClient().GetItemsFeed<TestArticle>();

        var pages = await query.EnumerateAsync().AsPages("4").ToListAsync();
        var single = (await query.ExecuteAsync("4")).Value;

        Assert.Null(Assert.Single(pages).ContinuationToken);
        Assert.Null(single.ContinuationToken);
        Assert.False(single.HasNextPage);
    }

    [Fact]
    public async Task FromPages_YieldsSuppliedPagesWithoutTransport()
    {
        var enumeration = DeliveryEnumeration<string>.FromPages(
        [
            new DeliveryPage<string> { Items = ["a", "b"], ContinuationToken = "next" },
            new DeliveryPage<string> { Items = ["c"], ContinuationToken = null },
        ]);

        Assert.Equal(["a", "b", "c"], await enumeration.ToListAsync());
    }

    private Task<List<string?>> ReadAsync<TQuery, TPage>(
        TQuery query,
        Action<TQuery> change,
        Func<TQuery, Task<IDeliveryResult<TPage>>> execute,
        Func<TPage, Task<IDeliveryResult<TPage>?>> fetchNext,
        Func<TPage, IPagination> pagination,
        Func<TPage, IEnumerable<string?>> read)
    {
        _api.DuringRequest = () => change(query);
        return StepAsync(execute(query), fetchNext, page =>
        {
            Assert.Equal(PagedApi.Codenames.Length, pagination(page).TotalCount);
            return read(page);
        });
    }

    private static async Task<List<string?>> StepAsync<TPage>(
        Task<IDeliveryResult<TPage>> firstPage,
        Func<TPage, Task<IDeliveryResult<TPage>?>> fetchNext,
        Func<TPage, IEnumerable<string?>> read)
    {
        var received = new List<string?>();
        for (var page = await firstPage; page is not null; page = await fetchNext(page.Value))
        {
            Assert.True(page.IsSuccess, page.Error?.Message);
            received.AddRange(read(page.Value));
            Assert.True(received.Count <= PagedApi.Codenames.Length, "Paging does not advance.");
        }

        return received;
    }

    private static string? ArticleTitle(IContentItem item) =>
        Assert.IsAssignableFrom<IContentItem<TestArticle>>(item).Elements.Title;

    private IDeliveryClient BuildClient()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ITypeProvider, TestArticleTypeProvider>();
        services.AddDeliveryClient(
            new DeliveryOptions { EnvironmentId = Guid.NewGuid().ToString() },
            d => d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => _api));

        return services.BuildServiceProvider().GetRequiredService<IDeliveryClient>();
    }

    private sealed record SentRequest(string Query, string? Token, bool WaitsForNewContent, bool IsCancelled);

    /// <summary>
    /// Serves five entries of any endpoint in pages of two, and records the requests. The continuation token of
    /// a page is the number of entries before it.
    /// </summary>
    private sealed class PagedApi : HttpMessageHandler
    {
        private const int PageSize = 2;

        public static readonly string[] Codenames = ["a", "b", "c", "d", "e"];

        public List<SentRequest> Requests { get; } = [];

        public Action DuringRequest { get; set; } = () => { };

        public bool FailsAfterTheFirstPage { get; set; }

        public bool SendsEmptyTokenAfterTheLastPage { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Requests.Count >= 6)
                throw new InvalidOperationException("The fixture allows at most two walks of three pages each.");
            DuringRequest();
            var query = HttpUtility.UrlDecode(request.RequestUri!.Query.TrimStart('?'));
            var token = request.Headers.TryGetValues("X-Continuation", out var values) ? values.Single() : null;
            Requests.Add(new SentRequest(
                query, token, request.Headers.Contains("X-KC-Wait-For-Loading-New-Content"), cancellationToken.IsCancellationRequested));
            cancellationToken.ThrowIfCancellationRequested();

            var skip = int.Parse(token ?? HttpUtility.ParseQueryString(query)["skip"] ?? "0");
            if (skip > 0 && FailsAfterTheFirstPage)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest) { RequestMessage = request });
            }

            var endpoint = request.RequestUri.Segments[^1];
            var next = skip + PageSize < Codenames.Length ? $"{skip + PageSize}" : null;
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = request,
                Content = new StringContent(BuildPage(endpoint, skip, next is not null), Encoding.UTF8, "application/json"),
            };
            if (endpoint is "items-feed" or "used-in" && (next is not null || SendsEmptyTokenAfterTheLastPage))
            {
                response.Headers.Add("X-Continuation", next ?? "");
            }

            return Task.FromResult(response);
        }

        private static string BuildPage(string endpoint, int skip, bool hasNextPage)
        {
            var codenames = Codenames.Skip(skip).Take(PageSize).ToArray();
            var entries = codenames.Select(codename => $$"""
                {
                  "system": {
                    "id": "{{Guid.NewGuid()}}", "name": "{{codename}}", "codename": "{{codename}}", "language": "default", "type": "article",
                    "collection": "default", "last_modified": "2024-01-01T00:00:00Z", "workflow": "default", "workflow_step": "published"
                  },
                  "elements": { "title": { "type": "text", "name": "Title", "value": "{{codename}}" } },
                  "terms": []
                }
                """);
            var collection = endpoint is "items-feed" or "used-in" ? "items" : endpoint;
            var nextPage = hasNextPage ? $"https://deliver.kontent.ai/{endpoint}?skip={skip + PageSize}&limit={PageSize}" : "";

            return $$"""
                {
                  "{{collection}}": [{{string.Join(",", entries)}}],
                  "modular_content": {},
                  "pagination": { "skip": {{skip}}, "limit": {{PageSize}}, "count": {{codenames.Length}}, "total_count": {{Codenames.Length}}, "next_page": "{{nextPage}}" }
                }
                """;
        }
    }

    private sealed class TestArticleTypeProvider : ITypeProvider
    {
        public Type? GetType(string contentType) => contentType == "article" ? typeof(TestArticle) : null;
        public string? GetCodename(Type contentType) => contentType == typeof(TestArticle) ? "article" : null;
    }

    private sealed record TestArticle
    {
        [JsonPropertyName("title")]
        public string? Title { get; init; }
    }
}
