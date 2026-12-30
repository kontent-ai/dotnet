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

    private static readonly Dictionary<string, (string Path, string Fixture, Func<IDeliveryClient, Task> ExecuteAsync)> Queries = new()
    {
        ["Item"] = ("items/article", "coffee_beverages_explained.json", c => c.GetItem("article").ExecuteAsync()),
        ["Items"] = ("items", "items.json", c => c.GetItems().ExecuteAsync()),
        ["ItemsFeed"] = ("items-feed", "articles_feed.json", c => c.GetItemsFeed().ExecuteAsync()),
        ["ItemUsedIn"] = ("items/article/used-in", "used_in.json", c => c.GetItemUsedIn("article").ExecuteAsync()),
        ["AssetUsedIn"] = ("assets/image/used-in", "used_in.json", c => c.GetAssetUsedIn("image").ExecuteAsync()),
        ["Type"] = ("types/article", "article.json", c => c.GetType("article").ExecuteAsync()),
        ["Types"] = ("types", "types_accessory.json", c => c.GetTypes().ExecuteAsync()),
        ["TypeElement"] = ("types/article/elements/title", "", c => c.GetContentElement("article", "title").ExecuteAsync()),
        ["Taxonomy"] = ("taxonomies/personas", "taxonomies_personas.json", c => c.GetTaxonomy("personas").ExecuteAsync()),
        ["Taxonomies"] = ("taxonomies", "taxonomies_multiple.json", c => c.GetTaxonomies().ExecuteAsync()),
        ["Languages"] = ("languages", "languages.json", c => c.GetLanguages().ExecuteAsync()),
    };

    public static TheoryData<string> QueryNames => [.. Queries.Keys];

    [Theory]
    [MemberData(nameof(QueryNames))]
    public async Task Success_LogsCompletion_AndStaleContentOnlyWhenReported(string query)
    {
        var fresh = await RunAsync(stale: false);
        AssertLog(fresh, LogEventIds.QueryCompleted, $"Completed {query} query");
        Assert.DoesNotContain(fresh, e => e.EventId == LogEventIds.QueryStaleContent);

        var stale = await RunAsync(stale: true);
        AssertLog(stale, LogEventIds.QueryCompleted, $"Completed {query} query");
        AssertLog(stale, LogEventIds.QueryStaleContent, "stale content");
        Assert.Equal(LogLevel.Information, stale.Single(e => e.EventId == LogEventIds.QueryCompleted).Level);
        Assert.Equal(LogLevel.Warning, stale.Single(e => e.EventId == LogEventIds.QueryStaleContent).Level);

        async Task<IReadOnlyCollection<LogEntry>> RunAsync(bool stale)
        {
            var (path, fixture, executeAsync) = Queries[query];
            var env = Guid.NewGuid().ToString();
            var headers = stale ? new[] { new KeyValuePair<string, string>("X-Stale-Content", "1") } : [];
            var body = fixture.Length > 0 ? await LoadFixtureAsync(fixture) : """{"type":"text","name":"Title","codename":"title"}""";
            var mockHttp = new MockHttpMessageHandler();
            mockHttp.When($"https://deliver.kontent.ai/{env}/{path}").Respond(headers, "application/json", body);
            var loggerProvider = new CollectingLoggerProvider();

            await executeAsync(CreateClient(env, mockHttp, loggerProvider));

            return loggerProvider.Entries;
        }
    }

    [Theory]
    [MemberData(nameof(QueryNames))]
    public async Task Failure_IsLoggedOnceAtError(string query)
    {
        var (path, _, executeAsync) = Queries[query];
        var env = Guid.NewGuid().ToString();
        var mockHttp = new MockHttpMessageHandler();
        mockHttp.When($"https://deliver.kontent.ai/{env}/{path}")
            .Respond(HttpStatusCode.BadRequest, "application/json", """{"message":"Failed","request_id":"req"}""");
        var loggerProvider = new CollectingLoggerProvider();

        await executeAsync(CreateClient(env, mockHttp, loggerProvider));

        AssertOnlyOutcome(loggerProvider.Entries, LogLevel.Error, $"Query {query} failed");
    }

    [Fact]
    public async Task Enumeration_FailedPage_LogsOnlyTheFailure()
    {
        // A walk reports a failed page like any other request, but no completed entry for each page it fetches.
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

        AssertOnlyOutcome(loggerProvider.Entries, LogLevel.Error, "Query ItemsFeed failed");
    }

    [Fact]
    public async Task Feed_FetchNextPageAsync_LogsEachStepLikeExecuteAsync()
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
        Assert.DoesNotContain(loggerProvider.Entries, e => e.Level > expectedLevel);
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
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task GenuineFailure_IsLoggedAtErrorOnce(HttpStatusCode statusCode)
    {
        var env = Guid.NewGuid().ToString();
        var mockHttp = new MockHttpMessageHandler();
        mockHttp.When($"https://deliver.kontent.ai/{env}/*")
            .Respond(statusCode, "application/json", """{"message":"Failed","request_id":"req"}""");

        var loggerProvider = new CollectingLoggerProvider();

        await CreateClient(env, mockHttp, loggerProvider).GetItem("article").ExecuteAsync();

        AssertOnlyOutcome(loggerProvider.Entries, LogLevel.Error, "Query Item failed");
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
