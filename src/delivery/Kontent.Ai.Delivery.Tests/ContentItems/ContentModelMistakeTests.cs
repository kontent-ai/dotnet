using System.Collections.Concurrent;
using System.Net;
using System.Text.Json.Serialization;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.ContentItems;
using Kontent.Ai.Delivery.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.ContentItems;

/// <summary>
/// Where a consumer finds out that content could not be mapped to its model. <see cref="BadModel"/> stands for anything
/// hydration throws: its property does not take the value the SDK builds for an asset element.
/// </summary>
public class ContentModelMistakeTests
{
    private readonly string _env = Guid.NewGuid().ToString();
    private readonly MockHttpMessageHandler _mock = new();
    private readonly CollectingLoggerProvider _logs = new();

    public static TheoryData<Query, bool> EveryQueryWithTheModelInEitherPlace()
    {
        var data = new TheoryData<Query, bool>();
        foreach (var query in Enum.GetValues<Query>())
        {
            data.Add(query, false);
            data.Add(query, true);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EveryQueryWithTheModelInEitherPlace))]
    public async Task EveryQuery_ReturnsTheFailureAndLogsItAsItsOneOutcome(Query query, bool inLinkedItem)
    {
        RespondWithPage();
        var client = CreateClient(inLinkedItem);

        var result = await ExecuteAsync(client, query, inLinkedItem);

        AssertModelFailure(result, ResponseSource.Origin);
        Assert.NotNull(result.RequestUrl);
        AssertOneFailedOutcome();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FeedWalk_LogsTheFailureAsThePagesOneOutcome(bool dynamic)
    {
        RespondWithPage();
        var client = CreateClient(inLinkedItem: true);

        await Assert.ThrowsAsync<DeliveryRequestException>(() => dynamic
            ? ReadFirstAsync(client.GetItemsFeed().EnumerateAsync())
            : ReadFirstAsync(client.GetItemsFeed<PageModel>().EnumerateAsync()));

        AssertOneFailedOutcome();
    }

    // The response is a 200 without an API error code, so nothing makes this an expected miss: it is logged at Error.
    private void AssertOneFailedOutcome()
    {
        var outcome = Assert.Single(
            _logs.Entries, entry => entry.EventId is LogEventIds.QueryCompleted or LogEventIds.QueryFailed);

        Assert.Equal(LogEventIds.QueryFailed, outcome.EventId);
        Assert.Equal(LogLevel.Error, outcome.Level);
        Assert.Matches(@" in \d+ms \(Status: OK, ", outcome.Message);
        Assert.Contains(NotMapped, outcome.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task FeedWalk_ThrowsADeliveryRequestExceptionWithTheCause(bool dynamic, bool inLinkedItem)
    {
        RespondWithPage();
        var client = CreateClient(inLinkedItem);

        var walk = (dynamic, inLinkedItem) switch
        {
            (true, _) => ReadFirstAsync(client.GetItemsFeed().EnumerateAsync()),
            (false, true) => ReadFirstAsync(client.GetItemsFeed<PageModel>().EnumerateAsync()),
            (false, false) => ReadFirstAsync(client.GetItemsFeed<BadModel>().EnumerateAsync()),
        };
        var exception = await Assert.ThrowsAsync<DeliveryRequestException>(() => walk);

        Assert.Equal(HttpStatusCode.OK, exception.StatusCode);
        Assert.IsType<InvalidCastException>(exception.InnerException);
        Assert.Contains(NotMapped, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ModelFailure_HasTheStatusOfABodyThatCannotBeDeserialized()
    {
        _mock.When($"https://deliver.kontent.ai/{_env}/items/unreadable").Respond("application/json", """{"item":{}}""");
        RespondWithPage();
        var client = CreateClient(inLinkedItem: false);

        var unreadable = await client.GetItem<BadModel>("unreadable").ExecuteAsync();
        var badModel = await client.GetItem<BadModel>("page").ExecuteAsync();

        Assert.False(unreadable.IsSuccess);
        Assert.Equal(unreadable.StatusCode, badModel.StatusCode);
        Assert.Equal(unreadable.ResponseSource, badModel.ResponseSource);
    }

    [Theory]
    [InlineData(Query.Item)]
    [InlineData(Query.Items)]
    public async Task HybridCache_KeepsTheEntryForModelsThatWork(Query query)
    {
        var requests = RespondWithPage();
        var client = CreateClient(inLinkedItem: false, d => d.UseHybridCache());

        AssertModelFailure(await ExecuteAsync(client, query, inLinkedItem: false), ResponseSource.Origin);
        AssertModelFailure(await ExecuteAsync(client, query, inLinkedItem: false), ResponseSource.Cache);
        var working = query is Query.Item
            ? Outcome.Of(await client.GetItem<GoodModel>("page").ExecuteAsync())
            : Outcome.Of(await client.GetItems<GoodModel>().ExecuteAsync());

        Assert.True(working.IsSuccess);
        Assert.Equal(ResponseSource.Cache, working.ResponseSource);
        Assert.Equal(1, requests.Sum(_mock.GetMatchCount));
    }

    [Theory]
    [InlineData(Query.Item)]
    [InlineData(Query.Items)]
    public async Task MemoryCache_StoresNothingForTheModelAndRequestsOncePerCall(Query query)
    {
        var requests = RespondWithPage();
        var client = CreateClient(inLinkedItem: true, d => d.UseMemoryCache());

        AssertModelFailure(await ExecuteAsync(client, query, inLinkedItem: true), ResponseSource.Origin);
        AssertModelFailure(await ExecuteAsync(client, query, inLinkedItem: true), ResponseSource.Origin);

        Assert.Equal(2, requests.Sum(_mock.GetMatchCount));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailSafe_DoesNotHideTheMistakeBehindAStaleCopy(bool hybrid)
    {
        static void FailSafe(DeliveryCacheOptions options) => options.IsFailSafeEnabled = true;
        var client = CreateClient(inLinkedItem: true, d => _ = hybrid ? d.UseHybridCache(FailSafe) : d.UseMemoryCache(FailSafe), out var cache);
        var url = $"https://deliver.kontent.ai/{_env}/items/page";
        _mock.Expect(url).Respond("application/json", SingleItem(PageItem.Replace("\"linked\"", string.Empty, StringComparison.Ordinal)));
        _mock.Expect(url).Respond("application/json", SingleItem(PageItem));

        var beforeTheLink = await client.GetItem<PageModel>("page").ExecuteAsync();
        await cache.InvalidateAsync(["item_page"]);
        var afterTheLink = await client.GetItem<PageModel>("page").ExecuteAsync();

        Assert.True(beforeTheLink.IsSuccess);
        AssertModelFailure(Outcome.Of(afterTheLink), ResponseSource.Origin);
        _mock.VerifyNoOutstandingExpectation();
    }

    [Theory]
    [InlineData(Query.Item, null)]
    [InlineData(Query.Item, false)]
    [InlineData(Query.Item, true)]
    [InlineData(Query.Items, null)]
    [InlineData(Query.Items, false)]
    [InlineData(Query.Items, true)]
    [InlineData(Query.Feed, null)]
    [InlineData(Query.DynamicItem, null)]
    [InlineData(Query.DynamicItems, null)]
    [InlineData(Query.DynamicFeed, null)]
    public async Task CancellationDuringHydration_IsStillThrown(Query query, bool? hybrid)
    {
        RespondWithPage();
        using var cancellation = new CancellationTokenSource();
        var client = CreateClient(
            new ModelProvider(typeof(PageModel), linkedType =>
            {
                cancellation.Cancel();
                return linkedType;
            }),
            d => _ = hybrid switch
            {
                true => d.UseHybridCache(),
                false => d.UseMemoryCache(),
                null => d,
            },
            out _);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ExecuteAsync(client, query, inLinkedItem: true, cancellation.Token));
    }

    [Fact]
    public async Task HybridHit_CancelledDuringHydration_IsStillThrown()
    {
        RespondWithPage();
        using var cancellation = new CancellationTokenSource();
        var client = CreateClient(inLinkedItem: false, d => d.UseHybridCache());
        await client.GetItem<GoodModel>("page").ExecuteAsync();
        CancellingModel.Cancellation.Value = cancellation;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => client.GetItem<CancellingModel>("page").ExecuteAsync(cancellation.Token));
    }

    [Fact]
    public async Task EmptyLinkedItemsElement_FillsAListProperty()
    {
        _mock.When($"https://deliver.kontent.ai/{_env}/items/page")
            .Respond("application/json", SingleItem(Item("page", "page", Element("links", "modular_content", "[]"))));
        var client = CreateClient(new ModelProvider(typeof(ListModel), static linkedType => linkedType), configure: null, out _);

        var result = await client.GetItem<ListModel>("page").ExecuteAsync();

        Assert.True(result.IsSuccess);
        Assert.Empty(result.Value.Elements.Links!);
    }

    private static void AssertModelFailure(Outcome result, ResponseSource source)
    {
        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.Equal(source, result.ResponseSource);
        Assert.IsType<InvalidCastException>(result.Error!.Exception);
        Assert.StartsWith(NotMapped, result.Error.Message, StringComparison.Ordinal);
    }

    private static async Task ReadFirstAsync<T>(IAsyncEnumerable<T> items)
    {
        await using var enumerator = items.GetAsyncEnumerator();
        await enumerator.MoveNextAsync();
    }

    private static async Task<Outcome> ExecuteAsync(
        IDeliveryClient client,
        Query query,
        bool inLinkedItem,
        CancellationToken cancellationToken = default) => query switch
        {
            Query.Item when inLinkedItem => Outcome.Of(await client.GetItem<PageModel>("page").ExecuteAsync(cancellationToken)),
            Query.Item => Outcome.Of(await client.GetItem<BadModel>("page").ExecuteAsync(cancellationToken)),
            Query.Items when inLinkedItem => Outcome.Of(await client.GetItems<PageModel>().ExecuteAsync(cancellationToken)),
            Query.Items => Outcome.Of(await client.GetItems<BadModel>().ExecuteAsync(cancellationToken)),
            Query.Feed when inLinkedItem => Outcome.Of(await client.GetItemsFeed<PageModel>().ExecuteAsync(cancellationToken)),
            Query.Feed => Outcome.Of(await client.GetItemsFeed<BadModel>().ExecuteAsync(cancellationToken)),
            Query.DynamicItem => Outcome.Of(await client.GetItem("page").ExecuteAsync(cancellationToken)),
            Query.DynamicItems => Outcome.Of(await client.GetItems().ExecuteAsync(cancellationToken)),
            _ => Outcome.Of(await client.GetItemsFeed().ExecuteAsync(cancellationToken)),
        };

    // A page that links one item. Either the page or the linked item has the model that cannot be filled.
    private IDeliveryClient CreateClient(bool inLinkedItem, Action<IDeliveryClientBuilder>? configure = null) =>
        CreateClient(inLinkedItem, configure, out _);

    private IDeliveryClient CreateClient(bool inLinkedItem, Action<IDeliveryClientBuilder>? configure, out IDeliveryCacheManager cache) =>
        CreateClient(new ModelProvider(inLinkedItem ? typeof(PageModel) : typeof(BadModel), static linkedType => linkedType), configure, out cache);

    private IDeliveryClient CreateClient(
        ITypeProvider typeProvider,
        Action<IDeliveryClientBuilder>? configure,
        out IDeliveryCacheManager cache)
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(_logs));
        services.AddDistributedMemoryCache();
        services.AddSingleton(typeProvider);
        services.AddDeliveryClient(new DeliveryOptions { EnvironmentId = _env, EnableResilience = false }, d =>
        {
            d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => _mock);
            configure?.Invoke(d);
        });
        var provider = services.BuildServiceProvider();
        cache = provider.GetService<IDeliveryCacheManager>()!;
        return provider.GetRequiredService<IDeliveryClient>();
    }

    private MockedRequest[] RespondWithPage() =>
    [
        _mock.When($"https://deliver.kontent.ai/{_env}/items/page").Respond("application/json", SingleItem(PageItem)),
        _mock.When($"https://deliver.kontent.ai/{_env}/items").Respond("application/json",
            $$"""{"items":[{{PageItem}}],"modular_content":{{ModularContent}},"pagination":{"skip":0,"limit":0,"count":1,"next_page":""} }"""),
        _mock.When($"https://deliver.kontent.ai/{_env}/items-feed").Respond("application/json",
            $$"""{"items":[{{PageItem}}],"modular_content":{{ModularContent}} }"""),
    ];

    private static string SingleItem(string item) => $$"""{"item":{{item}},"modular_content":{{ModularContent}} }""";

    private static string Item(string codename, string type, string elements) =>
        $$"""
        {
          "system": {
            "id": "{{Guid.NewGuid()}}", "name": "{{codename}}", "codename": "{{codename}}", "language": "default", "type": "{{type}}",
            "collection": "default", "sitemap_locations": [], "last_modified": "2026-12-01T10:00:00Z", "workflow": "default", "workflow_step": "published"
          },
          "elements": { {{elements}} }
        }
        """;

    private static string Element(string codename, string type, string value) =>
        $$"""
        "{{codename}}": { "type": "{{type}}", "name": "{{codename}}", "value": {{value}} }
        """;

    private const string AssetValue = """
        [{ "name": "a.png", "description": null, "type": "image/png", "size": 1, "url": "https://assets/a.png", "width": 1, "height": 1, "renditions": {} }]
        """;

    private const string NotMapped = "The content could not be mapped to its model.";

    private static readonly string ModularContent =
        $$"""{"linked": {{Item("linked", "linked_type", Element("images", "asset", AssetValue))}} }""";

    private static readonly string PageItem = Item("page", "page", string.Join(',',
        Element("images", "asset", AssetValue),
        Element("links", "modular_content", """["linked"]""")));

    public enum Query
    {
        Item,
        Items,
        Feed,
        DynamicItem,
        DynamicItems,
        DynamicFeed,
    }

    private sealed record Outcome(bool IsSuccess, HttpStatusCode StatusCode, IError? Error, ResponseSource ResponseSource, string? RequestUrl)
    {
        public static Outcome Of<T>(IDeliveryResult<T> result) =>
            new(result.IsSuccess, result.StatusCode, result.Error, result.ResponseSource, result.RequestUrl);
    }

    private sealed class ModelProvider(Type pageModel, Func<Type, Type> onLinkedType) : ITypeProvider
    {
        public Type? GetType(string contentType) => contentType switch
        {
            "page" => pageModel,
            "linked_type" => onLinkedType(typeof(BadModel)),
            _ => null,
        };

        public string? GetCodename(Type contentType) => "page";
    }

    public sealed class PageModel
    {
        [JsonPropertyName("links")]
        public IEnumerable<IEmbeddedContent>? Links { get; set; }
    }

    public sealed class BadModel
    {
        [JsonPropertyName("images")]
        public Asset[]? Images { get; set; }
    }

    public sealed class GoodModel
    {
        [JsonPropertyName("images")]
        public IEnumerable<Asset>? Images { get; set; }
    }

    public sealed class ListModel
    {
        [JsonPropertyName("links")]
        public List<IEmbeddedContent>? Links { get; set; }
    }

    public sealed class CancellingModel
    {
        internal static readonly AsyncLocal<CancellationTokenSource?> Cancellation = new();

        [JsonPropertyName("images")]
        public IEnumerable<Asset>? Images
        {
            get;
            set
            {
                field = value;
                Cancellation.Value?.Cancel();
            }
        }

        [JsonPropertyName("links")]
        public IEnumerable<IEmbeddedContent>? Links { get; set; }
    }

    private sealed record LogEntry(int EventId, LogLevel Level, string Message);

    private sealed class CollectingLoggerProvider : ILoggerProvider, ILogger
    {
        private readonly ConcurrentQueue<LogEntry> _entries = new();

        public IReadOnlyCollection<LogEntry> Entries => _entries;

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            _entries.Enqueue(new LogEntry(eventId.Id, logLevel, formatter(state, exception)));

        public void Dispose()
        {
            // Holds nothing to release.
        }
    }
}
