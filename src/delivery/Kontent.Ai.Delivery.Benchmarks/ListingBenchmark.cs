using BenchmarkDotNet.Attributes;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Benchmarks.ContentTypes;

namespace Kontent.Ai.Delivery.Benchmarks;

/// <summary>A recorded listing: six articles with rich text, some of them linked to each other.</summary>
public class ListingBenchmark
{
    private IDeliveryClient _client = null!; // Initialized in GlobalSetup
    private IDeliveryClient _memoryCached = null!;
    private IDeliveryClient _hybridCached = null!;

    [GlobalSetup]
    public async Task Setup()
    {
        var response = await BenchmarkClient.ReadFixtureAsync("full_articles.json");
        _client = BenchmarkClient.Create(response);
        _memoryCached = BenchmarkClient.CreateWithMemoryCache(response);
        _hybridCached = BenchmarkClient.CreateWithHybridCache(response);

        await BenchmarkClient.RequireSuccessAsync(Typed);
        await BenchmarkClient.RequireSuccessAsync(DynamicElements);
        await BenchmarkClient.RequireCacheHitAsync(MemoryHit);
        await BenchmarkClient.RequireCacheHitAsync(HybridHit);

        var runtimeTyped = await BenchmarkClient.RequireSuccessAsync(RuntimeTyped);
        if (!runtimeTyped.Items.All(static item => item is IContentItem<Article>))
        {
            throw new InvalidOperationException("The type provider did not resolve every item to its model.");
        }
    }

    [Benchmark]
    public Task<IDeliveryResult<IDeliveryItemListingResponse<Article>>> Typed() => GetItemsAsync(_client);

    /// <summary>No model in the query: the type provider picks one per item.</summary>
    [Benchmark]
    public Task<IDeliveryResult<IDeliveryItemListingResponse>> RuntimeTyped() => _client.GetItems().ExecuteAsync();

    /// <summary>No model at all: elements stay raw JSON.</summary>
    [Benchmark]
    public Task<IDeliveryResult<IDeliveryItemListingResponse<IDynamicElements>>> DynamicElements() =>
        _client.GetItems<IDynamicElements>().ExecuteAsync();

    [Benchmark]
    public Task<IDeliveryResult<IDeliveryItemListingResponse<Article>>> MemoryHit() => GetItemsAsync(_memoryCached);

    [Benchmark]
    public Task<IDeliveryResult<IDeliveryItemListingResponse<Article>>> HybridHit() => GetItemsAsync(_hybridCached);

    private static Task<IDeliveryResult<IDeliveryItemListingResponse<Article>>> GetItemsAsync(IDeliveryClient client) =>
        client.GetItems<Article>().Where(f => f.System("type").IsEqualTo("article")).ExecuteAsync();
}
