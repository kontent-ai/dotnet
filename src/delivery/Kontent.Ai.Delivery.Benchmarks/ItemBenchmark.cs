using BenchmarkDotNet.Attributes;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Benchmarks.ContentTypes;

namespace Kontent.Ai.Delivery.Benchmarks;

/// <summary>One article with rich text and two linked articles.</summary>
public class ItemBenchmark
{
    private IDeliveryClient _client = null!; // Initialized in GlobalSetup
    private IDeliveryClient _memoryCached = null!;
    private IDeliveryClient _hybridCached = null!;

    [GlobalSetup]
    public async Task Setup()
    {
        var response = await BenchmarkClient.ReadFixtureAsync("on_roasts.json");
        _client = BenchmarkClient.Create(response);
        _memoryCached = BenchmarkClient.CreateWithMemoryCache(response);
        _hybridCached = BenchmarkClient.CreateWithHybridCache(response);

        await BenchmarkClient.RequireSuccessAsync(Typed);
        await BenchmarkClient.RequireCacheHitAsync(MemoryHit);
        await BenchmarkClient.RequireCacheHitAsync(HybridHit);
    }

    [Benchmark]
    public Task<IDeliveryResult<IContentItem<Article>>> Typed() => GetItemAsync(_client);

    [Benchmark]
    public Task<IDeliveryResult<IContentItem<Article>>> MemoryHit() => GetItemAsync(_memoryCached);

    [Benchmark]
    public Task<IDeliveryResult<IContentItem<Article>>> HybridHit() => GetItemAsync(_hybridCached);

    private static Task<IDeliveryResult<IContentItem<Article>>> GetItemAsync(IDeliveryClient client) =>
        client.GetItem<Article>("on_roasts").ExecuteAsync();
}
