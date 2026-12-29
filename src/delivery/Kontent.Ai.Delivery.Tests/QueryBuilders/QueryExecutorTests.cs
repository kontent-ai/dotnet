using System.Net;
using Kontent.Ai.Common;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Api.QueryBuilders.Helpers;
using Kontent.Ai.Delivery.Caching;
using Kontent.Ai.Delivery.SharedModels;
using Kontent.Ai.Delivery.Tests.Models.ContentTypes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.QueryBuilders;

/// <summary>
/// Pins how a cached query's result is classified: only what the manager says about the value counts.
/// </summary>
public class QueryExecutorTests
{
    private static readonly IDeliveryResult<string> Fresh =
        DeliveryResult.Success("fresh", "url", HttpStatusCode.OK, false, null, ResponseSource.Origin, ["dep"]);

    [Fact]
    public async Task BackgroundRefreshRanTheFactory_StillReportsACacheHit()
    {
        var result = await RunAsync(Fresh, async factory =>
        {
            await factory();
            return new CacheResult<string>("cached", ["stored"]) { FromFactory = false };
        });

        Assert.Equal(ResponseSource.Cache, result.ResponseSource);
        Assert.Equal("cached", result.Value);
        Assert.Equal(["stored"], result.DependencyKeys);
    }

    [Fact]
    public async Task ServedStale_ReportsFailSafe()
    {
        var result = await RunAsync(Fresh, _ => Task.FromResult<CacheResult<string>?>(
            new CacheResult<string>("stale", []) { FromFactory = false, IsStale = true }));

        Assert.Equal(ResponseSource.FailSafe, result.ResponseSource);
    }

    [Fact]
    public async Task FactoryProducedTheValue_KeepsTheApiResultsMetadata()
    {
        var result = await RunAsync(Fresh, async factory =>
            new CacheResult<string>((await factory())!.Value, ["canonical"]) { FromFactory = true });

        Assert.Equal(ResponseSource.Origin, result.ResponseSource);
        Assert.Equal("url", result.RequestUrl);
        Assert.Equal(["canonical"], result.DependencyKeys);
    }

    [Fact]
    public async Task AnotherCallRanTheFactory_ItsOutageIsThisCallsAnswer()
    {
        var error = new Error();
        var failure = DeliveryResult.Failure<string>("url", HttpStatusCode.ServiceUnavailable, error);

        var result = await RunAsync(Fresh, _ => throw new OriginUnavailableException(failure));

        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, result.StatusCode);
        Assert.Same(error, result.Error);
    }

    [Fact]
    public async Task ManagerSkippedTheFactory_FailsWithoutAnInventedStatus()
    {
        var env = Guid.NewGuid().ToString();
        var mock = new MockHttpMessageHandler();
        var request = mock.When($"https://deliver.kontent.ai/{env}/items/coffee").Respond("application/json", "{}");
        var services = new ServiceCollection();
        services.AddDeliveryClient(new DeliveryOptions { EnvironmentId = env }, delivery =>
        {
            delivery.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mock);
            delivery.UseCacheManager(_ => new FakeManager(_ => Task.FromResult<CacheResult<string>?>(null)));
        });
        using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<IDeliveryClient>().GetItem<Article>("coffee").ExecuteAsync();

        Assert.False(result.IsSuccess);
        Assert.Equal(default, result.StatusCode);
        Assert.Contains("IDeliveryCacheManager", result.Error?.Message, StringComparison.Ordinal);
        Assert.Contains("'Item' query 'coffee'", result.Error?.Message, StringComparison.Ordinal);
        Assert.Equal(0, mock.GetMatchCount(request));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, false)]
    [InlineData(HttpStatusCode.Forbidden, false)]
    [InlineData(HttpStatusCode.BadRequest, false)]
    [InlineData(default(HttpStatusCode), true)]
    [InlineData(HttpStatusCode.RequestTimeout, true)]
    [InlineData(HttpStatusCode.TooManyRequests, true)]
    [InlineData(HttpStatusCode.InternalServerError, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, true)]
    public async Task FailedFetch_ThrowsIntoTheManagerForOutagesOnly_AndSurfacesTheFailure(HttpStatusCode status, bool isOutage)
    {
        var error = new Error();
        Exception? seenByManager = null;

        var result = await RunAsync(DeliveryResult.Failure<string>("url", status, error), async factory =>
        {
            seenByManager = await Record.ExceptionAsync(factory);
            return seenByManager is null ? null : throw seenByManager;
        });

        Assert.Equal(isOutage, seenByManager is OriginUnavailableException);
        Assert.False(result.IsSuccess);
        Assert.Equal(status, result.StatusCode);
        Assert.Same(error, result.Error);
    }

    private static Task<IDeliveryResult<string>> RunAsync(
        IDeliveryResult<string> origin,
        Func<Func<Task<CacheEntry<string>?>>, Task<CacheResult<string>?>> manager)
    {
        var cache = new QueryCache(new FakeManager(manager), new CacheEnvironment("env"), new FixedOptions(new DeliveryOptions { EnvironmentId = "env" }));
        return new QueryExecutor("Test", "test", NullLogger.Instance, cache).ExecuteCachedAsync(
            default, () => "key", (_, _) => Task.FromResult(origin), CancellationToken.None);
    }

    private sealed class FixedOptions(DeliveryOptions options) : IOptionsAccessor<DeliveryOptions>
    {
        public DeliveryOptions Current => options;
    }

    private sealed class FakeManager(Func<Func<Task<CacheEntry<string>?>>, Task<CacheResult<string>?>> behavior) : IDeliveryCacheManager
    {
        public async Task<CacheResult<T>?> GetOrSetAsync<T>(
            string cacheKey,
            Func<CancellationToken, Task<CacheEntry<T>?>> factory,
            TimeSpan? expiration = null,
            CancellationToken cancellationToken = default)
            where T : class
            => (CacheResult<T>?)(object?)await behavior(async () => (CacheEntry<string>?)(object?)await factory(cancellationToken));

        public Task<bool> InvalidateAsync(string[] dependencyKeys, CancellationToken cancellationToken = default) => Task.FromResult(true);
    }
}
