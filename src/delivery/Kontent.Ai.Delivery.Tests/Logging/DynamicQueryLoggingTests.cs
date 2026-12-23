using System.Collections.Concurrent;
using System.Net;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.Logging;

public class DynamicQueryLoggingTests
{
    private const string ElapsedTime = @" in \d+ms ";

    [Fact]
    public async Task DynamicGetItem_Success_EmitsStartingAndCompletedLogs()
    {
        var env = Guid.NewGuid().ToString();
        var baseUrl = $"https://deliver.kontent.ai/{env}";
        var itemCodename = "coffee_beverages_explained";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When($"{baseUrl}/items/{itemCodename}")
            .Respond("application/json", await LoadFixtureAsync($"{itemCodename}.json"));

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetItem(itemCodename).ExecuteAsync();

        Assert.True(result.IsSuccess);
        AssertLog(loggerProvider.Entries, LogEventIds.QueryStarting, "Starting Item query");
        AssertLog(loggerProvider.Entries, LogEventIds.QueryCompleted, "Completed Item query");
    }

    [Fact]
    public async Task DynamicGetItem_Failure_EmitsFailedLog()
    {
        var env = Guid.NewGuid().ToString();
        var baseUrl = $"https://deliver.kontent.ai/{env}";
        var itemCodename = "missing_item";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When($"{baseUrl}/items/{itemCodename}")
            .Respond(HttpStatusCode.NotFound, "application/json", """{"message":"Not found","request_id":"req","error_code":100}""");

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetItem(itemCodename).ExecuteAsync();

        Assert.False(result.IsSuccess);
        AssertLog(loggerProvider.Entries, LogEventIds.QueryStarting, "Starting Item query");
        AssertOnlyOutcome(loggerProvider.Entries, LogLevel.Information, "Query Item failed");
        Assert.DoesNotContain(loggerProvider.Entries, e => e.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task DynamicGetItems_Success_EmitsStartingAndCompletedLogs()
    {
        var env = Guid.NewGuid().ToString();
        var baseUrl = $"https://deliver.kontent.ai/{env}";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When($"{baseUrl}/items")
            .Respond("application/json", await LoadFixtureAsync("items.json"));

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetItems().ExecuteAsync();

        Assert.True(result.IsSuccess);
        AssertLog(loggerProvider.Entries, LogEventIds.QueryStarting, "Starting Items query");
        AssertLog(loggerProvider.Entries, LogEventIds.QueryCompleted, "Completed Items query");
    }

    [Fact]
    public async Task DynamicGetItems_Failure_EmitsFailedLog()
    {
        var env = Guid.NewGuid().ToString();
        var baseUrl = $"https://deliver.kontent.ai/{env}";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When($"{baseUrl}/items")
            .Respond(HttpStatusCode.InternalServerError, "text/plain", "Server error");

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetItems().ExecuteAsync();

        Assert.False(result.IsSuccess);
        AssertLog(loggerProvider.Entries, LogEventIds.QueryStarting, "Starting Items query");
        AssertOnlyOutcome(loggerProvider.Entries, LogLevel.Error, "Query Items failed");
    }

    [Fact]
    public async Task GetType_Failure_EmitsFailedLog()
    {
        var env = Guid.NewGuid().ToString();
        var baseUrl = $"https://deliver.kontent.ai/{env}";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When($"{baseUrl}/types/missing_type")
            .Respond(HttpStatusCode.NotFound, "application/json", """{"message":"Not found","request_id":"req"}""");

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetType("missing_type").ExecuteAsync();

        Assert.False(result.IsSuccess);
        AssertLog(loggerProvider.Entries, LogEventIds.QueryStarting, "Starting Type query");
        AssertLog(loggerProvider.Entries, LogEventIds.QueryFailed, "Query Type failed");
    }

    [Fact]
    public async Task GetTypes_Failure_EmitsFailedLog()
    {
        var env = Guid.NewGuid().ToString();
        var baseUrl = $"https://deliver.kontent.ai/{env}";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When($"{baseUrl}/types")
            .Respond(HttpStatusCode.InternalServerError, "text/plain", "Server error");

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetTypes().ExecuteAsync();

        Assert.False(result.IsSuccess);
        AssertLog(loggerProvider.Entries, LogEventIds.QueryStarting, "Starting Types query");
        AssertLog(loggerProvider.Entries, LogEventIds.QueryFailed, "Query Types failed");
    }

    [Fact]
    public async Task GetTaxonomy_Failure_EmitsFailedLog()
    {
        var env = Guid.NewGuid().ToString();
        var baseUrl = $"https://deliver.kontent.ai/{env}";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When($"{baseUrl}/taxonomies/missing_taxonomy")
            .Respond(HttpStatusCode.NotFound, "application/json", """{"message":"Not found","request_id":"req"}""");

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetTaxonomy("missing_taxonomy").ExecuteAsync();

        Assert.False(result.IsSuccess);
        AssertLog(loggerProvider.Entries, LogEventIds.QueryStarting, "Starting Taxonomy query");
        AssertLog(loggerProvider.Entries, LogEventIds.QueryFailed, "Query Taxonomy failed");
    }

    [Fact]
    public async Task GetTaxonomies_Failure_EmitsFailedLog()
    {
        var env = Guid.NewGuid().ToString();
        var baseUrl = $"https://deliver.kontent.ai/{env}";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When($"{baseUrl}/taxonomies")
            .Respond(HttpStatusCode.InternalServerError, "text/plain", "Server error");

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetTaxonomies().ExecuteAsync();

        Assert.False(result.IsSuccess);
        AssertLog(loggerProvider.Entries, LogEventIds.QueryStarting, "Starting Taxonomies query");
        AssertLog(loggerProvider.Entries, LogEventIds.QueryFailed, "Query Taxonomies failed");
    }

    [Fact]
    public async Task GetLanguages_Success_EmitsStartingAndCompletedLogs()
    {
        var env = Guid.NewGuid().ToString();
        var baseUrl = $"https://deliver.kontent.ai/{env}";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When($"{baseUrl}/languages")
            .Respond("application/json", await LoadFixtureAsync("languages.json"));

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetLanguages().ExecuteAsync();

        Assert.True(result.IsSuccess);
        AssertLog(loggerProvider.Entries, LogEventIds.QueryStarting, "Starting Languages query");
        AssertLog(loggerProvider.Entries, LogEventIds.QueryCompleted, "Completed Languages query");
    }

    [Fact]
    public async Task GetLanguages_Failure_EmitsFailedLog()
    {
        var env = Guid.NewGuid().ToString();
        var baseUrl = $"https://deliver.kontent.ai/{env}";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When($"{baseUrl}/languages")
            .Respond(HttpStatusCode.InternalServerError, "text/plain", "Server error");

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetLanguages().ExecuteAsync();

        Assert.False(result.IsSuccess);
        AssertLog(loggerProvider.Entries, LogEventIds.QueryStarting, "Starting Languages query");
        AssertOnlyOutcome(loggerProvider.Entries, LogLevel.Error, "Query Languages failed");
    }

    [Fact]
    public async Task GetContentElement_Success_EmitsStartingAndCompletedLogs()
    {
        var env = Guid.NewGuid().ToString();
        var baseUrl = $"https://deliver.kontent.ai/{env}";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When($"{baseUrl}/types/article/elements/title")
            .Respond("application/json", "{\"type\":\"text\",\"name\":\"Title\",\"codename\":\"title\"}");

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetContentElement("article", "title").ExecuteAsync();

        Assert.True(result.IsSuccess);
        AssertLog(loggerProvider.Entries, LogEventIds.QueryStarting, "Starting TypeElement query");
        AssertLog(loggerProvider.Entries, LogEventIds.QueryCompleted, "Completed TypeElement query");
    }

    [Fact]
    public async Task GetContentElement_Failure_EmitsFailedLog()
    {
        var env = Guid.NewGuid().ToString();
        var baseUrl = $"https://deliver.kontent.ai/{env}";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When($"{baseUrl}/types/article/elements/title")
            .Respond(HttpStatusCode.NotFound, "application/json", """{"message":"Not found","request_id":"req","error_code":102}""");

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetContentElement("article", "title").ExecuteAsync();

        Assert.False(result.IsSuccess);
        AssertLog(loggerProvider.Entries, LogEventIds.QueryStarting, "Starting TypeElement query");
        AssertOnlyOutcome(loggerProvider.Entries, LogLevel.Information, "Query TypeElement failed");
        Assert.DoesNotContain(loggerProvider.Entries, e => e.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task GetType_StaleContent_EmitsStaleContentLog()
    {
        var env = Guid.NewGuid().ToString();
        var baseUrl = $"https://deliver.kontent.ai/{env}";
        var headers = new[] { new KeyValuePair<string, string>("X-Stale-Content", "1") };
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When($"{baseUrl}/types/article")
            .Respond(headers, "application/json", await LoadFixtureAsync("article.json"));

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetType("article").ExecuteAsync();

        Assert.True(result.IsSuccess);
        Assert.True(result.HasStaleContent);
        AssertLog(loggerProvider.Entries, LogEventIds.QueryStaleContent, "stale content");
    }

    [Fact]
    public async Task GetTypes_StaleContent_EmitsStaleContentLog()
    {
        var env = Guid.NewGuid().ToString();
        var baseUrl = $"https://deliver.kontent.ai/{env}";
        var headers = new[] { new KeyValuePair<string, string>("X-Stale-Content", "1") };
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When($"{baseUrl}/types")
            .Respond(headers, "application/json", await LoadFixtureAsync("types_accessory.json"));

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetTypes().ExecuteAsync();

        Assert.True(result.IsSuccess);
        Assert.True(result.HasStaleContent);
        AssertLog(loggerProvider.Entries, LogEventIds.QueryStaleContent, "stale content");
    }

    [Fact]
    public async Task GetLanguages_StaleContent_EmitsStaleContentLog()
    {
        var env = Guid.NewGuid().ToString();
        var baseUrl = $"https://deliver.kontent.ai/{env}";
        var headers = new[] { new KeyValuePair<string, string>("X-Stale-Content", "1") };
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When($"{baseUrl}/languages")
            .Respond(headers, "application/json", await LoadFixtureAsync("languages.json"));

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetLanguages().ExecuteAsync();

        Assert.True(result.IsSuccess);
        Assert.True(result.HasStaleContent);
        AssertLog(loggerProvider.Entries, LogEventIds.QueryStaleContent, "stale content");
    }

    [Fact]
    public async Task GetContentElement_StaleContent_EmitsStaleContentLog()
    {
        var env = Guid.NewGuid().ToString();
        var baseUrl = $"https://deliver.kontent.ai/{env}";
        var headers = new[] { new KeyValuePair<string, string>("X-Stale-Content", "1") };
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When($"{baseUrl}/types/article/elements/title")
            .Respond(headers, "application/json", "{\"type\":\"text\",\"name\":\"Title\",\"codename\":\"title\"}");

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetContentElement("article", "title").ExecuteAsync();

        Assert.True(result.IsSuccess);
        Assert.True(result.HasStaleContent);
        AssertLog(loggerProvider.Entries, LogEventIds.QueryStaleContent, "stale content");
    }

    [Fact]
    public async Task Enumeration_TwoPageWalk_LogsStartedAndCompletedWithAccumulatedCounts()
    {
        var env = Guid.NewGuid().ToString();
        var feedUrl = $"https://deliver.kontent.ai/{env}/items-feed";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When(feedUrl)
            .With(req => !req.Headers.Contains("X-Continuation"))
            .Respond(_ => CreateFeedResponse(["a", "b"], "token"));

        mockHttp.When(feedUrl)
            .With(req => req.Headers.Contains("X-Continuation"))
            .Respond(_ => CreateFeedResponse(["c"], null));

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var items = new List<IContentItem>();
        await foreach (var item in client.GetItemsFeed().EnumerateAsync())
        {
            items.Add(item);
        }

        Assert.Equal(3, items.Count);
        AssertLog(loggerProvider.Entries, LogEventIds.PaginationStarted, "ItemsFeed");

        // Pin which count is which: bare "2" and "3" would pass on a transposition too.
        var completed = Assert.Single(loggerProvider.Entries, e => e.EventId == LogEventIds.PaginationCompleted);
        Assert.Contains("2 pages", completed.Message, StringComparison.Ordinal);
        Assert.Contains("3 items", completed.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Enumeration_FailedPage_LogsStartedButNotCompleted()
    {
        var env = Guid.NewGuid().ToString();
        var feedUrl = $"https://deliver.kontent.ai/{env}/items-feed";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When(feedUrl)
            .With(req => !req.Headers.Contains("X-Continuation"))
            .Respond(_ => CreateFeedResponse(["a"], "token"));

        mockHttp.When(feedUrl)
            .With(req => req.Headers.Contains("X-Continuation"))
            .Respond(HttpStatusCode.ServiceUnavailable);

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        await Assert.ThrowsAsync<DeliveryRequestException>(async () =>
        {
            await foreach (var _ in client.GetItemsFeed().EnumerateAsync())
            {
                // The second pull throws; nothing should reach the body twice.
            }
        });

        AssertLog(loggerProvider.Entries, LogEventIds.PaginationStarted, "ItemsFeed");
        Assert.DoesNotContain(loggerProvider.Entries, e => e.EventId == LogEventIds.PaginationCompleted);
    }

    [Fact]
    public async Task Feed_ExecuteAsync_Failure_LogsTheQueryFailedFamilyLikeEveryOtherQuery()
    {
        var env = Guid.NewGuid().ToString();
        var mockHttp = new MockHttpMessageHandler();
        mockHttp.When($"https://deliver.kontent.ai/{env}/items-feed")
            .Respond(HttpStatusCode.NotFound, "application/json", """{"message":"Not found","request_id":"req","error_code":105}""");

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetItemsFeed().ExecuteAsync();

        Assert.False(result.IsSuccess);
        AssertLog(loggerProvider.Entries, LogEventIds.QueryStarting, "Starting ItemsFeed query");
        AssertOnlyOutcome(loggerProvider.Entries, LogLevel.Error, "Query ItemsFeed failed");
    }

    [Fact]
    public async Task UsedIn_ExecuteAsync_Failure_LogsTheQueryFailedFamilyLikeEveryOtherQuery()
    {
        var env = Guid.NewGuid().ToString();
        var mockHttp = new MockHttpMessageHandler();
        mockHttp.When($"https://deliver.kontent.ai/{env}/items/article/used-in")
            .Respond(HttpStatusCode.NotFound, "application/json", """{"message":"Not found","request_id":"req","error_code":100}""");

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetItemUsedIn("article").ExecuteAsync();

        Assert.False(result.IsSuccess);
        AssertLog(loggerProvider.Entries, LogEventIds.QueryStarting, "Starting ItemUsedIn query");
        AssertOnlyOutcome(loggerProvider.Entries, LogLevel.Information, "Query ItemUsedIn failed");
        Assert.DoesNotContain(loggerProvider.Entries, e => e.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task Enumeration_FailedPage_LogsQueryFailedWithoutPerPageStartedOrCompleted()
    {
        // A walk reports its failures like any other request, but is bracketed once by Pagination* rather than
        // emitting a QueryStarting/QueryCompleted pair for every page it fetches.
        var env = Guid.NewGuid().ToString();
        var feedUrl = $"https://deliver.kontent.ai/{env}/items-feed";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When(feedUrl)
            .With(req => !req.Headers.Contains("X-Continuation"))
            .Respond(_ => CreateFeedResponse(["a"], "token"));

        mockHttp.When(feedUrl)
            .With(req => req.Headers.Contains("X-Continuation"))
            .Respond(HttpStatusCode.ServiceUnavailable);

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        await Assert.ThrowsAsync<DeliveryRequestException>(async () =>
        {
            await foreach (var _ in client.GetItemsFeed().EnumerateAsync())
            {
                // The second pull throws.
            }
        });

        // One query, one name: the pagination and query event families must agree on it.
        AssertLog(loggerProvider.Entries, LogEventIds.QueryFailed, "Query ItemsFeed failed");
        AssertLog(loggerProvider.Entries, LogEventIds.PaginationStarted, "ItemsFeed");
        Assert.DoesNotContain(loggerProvider.Entries, e => e.EventId == LogEventIds.QueryStarting);
        Assert.DoesNotContain(loggerProvider.Entries, e => e.EventId == LogEventIds.QueryCompleted);
        Assert.DoesNotContain(loggerProvider.Entries, e => e.EventId == LogEventIds.PaginationCompleted);
    }

    [Fact]
    public async Task Feed_FetchNextPageAsync_BracketsEachStepLikeExecuteAsync()
    {
        // Step, resume and walk are presented as peers, so stepping must not be the one route that logs nothing:
        // a manual FetchNextPageAsync loop should log the same as the equivalent ExecuteAsync(token) loop.
        var env = Guid.NewGuid().ToString();
        var feedUrl = $"https://deliver.kontent.ai/{env}/items-feed";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.When(feedUrl)
            .With(req => !req.Headers.Contains("X-Continuation"))
            .Respond(_ => CreateFeedResponse(["a"], "token"));

        mockHttp.When(feedUrl)
            .With(req => req.Headers.Contains("X-Continuation"))
            .Respond(_ => CreateFeedResponse(["b"], null));

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var first = await client.GetItemsFeed().ExecuteAsync();
        Assert.True(first.IsSuccess);
        var second = await first.Value.FetchNextPageAsync();
        Assert.NotNull(second);
        Assert.True(second.IsSuccess);

        Assert.Equal(2, loggerProvider.Entries.Count(e => e.EventId == LogEventIds.QueryStarting));
        Assert.Equal(2, loggerProvider.Entries.Count(e => e.EventId == LogEventIds.QueryCompleted));
    }

    [Fact]
    public async Task Enumeration_MissingItemPage_LogsNothingAtError()
    {
        var env = Guid.NewGuid().ToString();
        var mockHttp = new MockHttpMessageHandler();
        mockHttp.When($"https://deliver.kontent.ai/{env}/*")
            .Respond(HttpStatusCode.NotFound, "application/json", """{"message":"Not found","request_id":"req","error_code":100}""");

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        await Assert.ThrowsAsync<DeliveryRequestException>(async () =>
        {
            await foreach (var _ in client.GetItemUsedIn("article").EnumerateAsync())
            {
                // The first pull throws.
            }
        });

        AssertOnlyOutcome(loggerProvider.Entries, LogLevel.Information, "Query ItemUsedIn failed");
        Assert.DoesNotContain(loggerProvider.Entries, e => e.Level >= LogLevel.Error);
    }

    [Theory]
    [InlineData(100, LogLevel.Information)]
    [InlineData(101, LogLevel.Information)]
    [InlineData(102, LogLevel.Information)]
    [InlineData(104, LogLevel.Information)]
    [InlineData(1, LogLevel.Error)]
    [InlineData(105, LogLevel.Error)]
    [InlineData(106, LogLevel.Error)]
    public async Task NotFound_IsLoggedAtInformationOnlyForMissingContent(int errorCode, LogLevel expectedLevel)
    {
        var env = Guid.NewGuid().ToString();
        var mockHttp = new MockHttpMessageHandler();
        mockHttp.When($"https://deliver.kontent.ai/{env}/*")
            .Respond(HttpStatusCode.NotFound, "application/json", $$"""{"message":"Not found","request_id":"req","error_code":{{errorCode}}}""");

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetItem("article").ExecuteAsync();

        Assert.Equal(errorCode, result.Error?.ErrorCode);
        AssertOnlyOutcome(loggerProvider.Entries, expectedLevel, "Query Item failed");
    }

    [Theory]
    [InlineData("application/json", """{"message":"Not found"}""")]
    [InlineData("application/json", """{"error":"no route","error_code":100}""")]
    [InlineData("text/html", "<html><body>404 Not Found</body></html>")]
    public async Task NotFound_WithoutTheApiErrorCode_IsLoggedAtError(string contentType, string body)
    {
        var env = Guid.NewGuid().ToString();
        var mockHttp = new MockHttpMessageHandler();
        mockHttp.When($"https://deliver.kontent.ai/{env}/*").Respond(HttpStatusCode.NotFound, contentType, body);

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetItem("article").ExecuteAsync();

        Assert.Equal(HttpStatusCode.NotFound, result.StatusCode);
        AssertOnlyOutcome(loggerProvider.Entries, LogLevel.Error, "Query Item failed");
    }

    [Fact]
    public async Task UnreadableSuccess_IsLoggedWithoutItsBody()
    {
        var env = Guid.NewGuid().ToString();
        var mockHttp = new MockHttpMessageHandler();
        mockHttp.When($"https://deliver.kontent.ai/{env}/*")
            .Respond("application/json", """{"item":{"system":{"name":"Unpublished"},"elements":{}},"modular_content":{}}""");

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        var result = await client.GetItem("item").ExecuteAsync();

        Assert.False(result.IsSuccess);
        AssertOnlyOutcome(loggerProvider.Entries, LogLevel.Error, "could not be read");
        Assert.DoesNotContain(loggerProvider.Entries, e => e.Message.Contains("Unpublished", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task GenuineFailure_IsLoggedAtErrorOnce(HttpStatusCode statusCode)
    {
        var env = Guid.NewGuid().ToString();
        var mockHttp = new MockHttpMessageHandler();
        mockHttp.When($"https://deliver.kontent.ai/{env}/*")
            .Respond(statusCode, "application/json", """{"message":"Failed","request_id":"req"}""");

        var loggerProvider = new CollectingLoggerProvider();
        var client = CreateClient(env, mockHttp, loggerProvider);

        await client.GetItem("article").ExecuteAsync();
        await client.GetItemsFeed().ExecuteAsync();
        await client.GetItemUsedIn("article").ExecuteAsync();

        Assert.Collection(
            loggerProvider.Entries.Where(e => e.EventId is LogEventIds.QueryFailed or LogEventIds.QueryCompleted),
            e => AssertFailure(e, "Query Item failed"),
            e => AssertFailure(e, "Query ItemsFeed failed"),
            e => AssertFailure(e, "Query ItemUsedIn failed"));

        static void AssertFailure(LogEntry entry, string messageFragment)
        {
            Assert.Equal(LogEventIds.QueryFailed, entry.EventId);
            Assert.Equal(LogLevel.Error, entry.Level);
            Assert.Contains(messageFragment, entry.Message, StringComparison.Ordinal);
            Assert.Matches(ElapsedTime, entry.Message);
        }
    }

    private static HttpResponseMessage CreateFeedResponse(IReadOnlyList<string> codenames, string? continuationToken)
    {
        var itemsJson = string.Join(",", codenames.Select(codename =>
            $"{{\"system\": {{\"id\": \"{Guid.NewGuid()}\", \"name\": \"{codename}\", \"codename\": \"{codename}\", \"language\": \"default\", \"type\": \"article\", \"collection\": \"default\", \"last_modified\": \"2024-01-01T00:00:00Z\"}}, \"elements\": {{}}}}"));

        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent($"{{\"items\": [{itemsJson}], \"modular_content\": {{}}}}", System.Text.Encoding.UTF8, "application/json")
        };

        if (!string.IsNullOrEmpty(continuationToken))
        {
            response.Headers.Add("X-Continuation", continuationToken);
        }

        return response;
    }

    private static IDeliveryClient CreateClient(string env, MockHttpMessageHandler mockHttp, CollectingLoggerProvider loggerProvider)
    {
        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.SetMinimumLevel(LogLevel.Debug);
            builder.AddProvider(loggerProvider);
        });

        services.AddDeliveryClient(new DeliveryOptions { EnvironmentId = env }, d =>
        {
            d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mockHttp);
            d.TuneRetry(retry => retry.Delay = TimeSpan.FromMilliseconds(1));
        });

        return services.BuildServiceProvider().GetRequiredService<IDeliveryClient>();
    }

    private static async Task<string> LoadFixtureAsync(string filename)
    {
        var path = Path.Combine(
            Environment.CurrentDirectory,
            $"Fixtures{Path.DirectorySeparatorChar}DeliveryClient{Path.DirectorySeparatorChar}{filename}");
        return await File.ReadAllTextAsync(path);
    }

    private static void AssertLog(IEnumerable<LogEntry> entries, int eventId, string messageFragment) => Assert.Contains(entries, e => e.EventId == eventId && e.Message.Contains(messageFragment, StringComparison.Ordinal));

    private static void AssertOnlyOutcome(IReadOnlyCollection<LogEntry> entries, LogLevel level, string messageFragment)
    {
        var outcome = Assert.Single(entries, e => e.EventId is LogEventIds.QueryFailed or LogEventIds.QueryCompleted);
        Assert.Equal(LogEventIds.QueryFailed, outcome.EventId);
        Assert.Equal(level, outcome.Level);
        Assert.Contains(messageFragment, outcome.Message, StringComparison.Ordinal);
        Assert.Matches(ElapsedTime, outcome.Message);
    }

    private sealed record LogEntry(int EventId, LogLevel Level, string Message, string CategoryName);

    private sealed class CollectingLoggerProvider : ILoggerProvider
    {
        private readonly ConcurrentQueue<LogEntry> _entries = new();

        public IReadOnlyCollection<LogEntry> Entries => _entries.ToArray();

        public ILogger CreateLogger(string categoryName) => new CollectingLogger(categoryName, _entries);

        public void Dispose()
        {
        }
    }

    private sealed class CollectingLogger(string categoryName, ConcurrentQueue<LogEntry> entries) : ILogger
    {
        public IDisposable BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            entries.Enqueue(new LogEntry(
                eventId.Id,
                logLevel,
                formatter(state, exception),
                categoryName));
        }

        private sealed class NullScope : IDisposable
        {
            public static NullScope Instance { get; } = new();

            public void Dispose()
            {
            }
        }
    }
}
