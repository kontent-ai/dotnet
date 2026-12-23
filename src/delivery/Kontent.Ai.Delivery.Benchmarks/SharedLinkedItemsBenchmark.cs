using System.Text.Json;
using System.Text.Json.Nodes;
using BenchmarkDotNet.Attributes;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Benchmarks.ContentTypes;

namespace Kontent.Ai.Delivery.Benchmarks;

/// <summary>A listing whose roots all reach the same five linked items.</summary>
public class SharedLinkedItemsBenchmark
{
    private IDeliveryClient _client = null!; // Initialized in GlobalSetup
    private IDeliveryClient _memoryCached = null!;
    private IDeliveryClient _hybridCached = null!;

    [Params(1, 20)]
    public int Roots { get; set; }

    [GlobalSetup]
    public async Task Setup()
    {
        var response = RepeatRoot(await BenchmarkClient.ReadFixtureAsync("full_articles.json"));
        _client = BenchmarkClient.Create(response);
        _memoryCached = BenchmarkClient.CreateWithMemoryCache(response);
        _hybridCached = BenchmarkClient.CreateWithHybridCache(response);

        await BenchmarkClient.RequireCacheHitAsync(MemoryHit);
        await BenchmarkClient.RequireCacheHitAsync(HybridHit);

        var typed = await BenchmarkClient.RequireSuccessAsync(Typed);
        if (typed.Items.Count != Roots || !typed.Items.All(static item => item.Elements.RelatedArticles?.Count() == 2))
        {
            throw new InvalidOperationException("The listing does not have the expected roots and linked items.");
        }
    }

    [Benchmark]
    public Task<IDeliveryResult<IDeliveryItemListingResponse<Article>>> Typed() => GetItemsAsync(_client);

    [Benchmark]
    public Task<IDeliveryResult<IDeliveryItemListingResponse<Article>>> MemoryHit() => GetItemsAsync(_memoryCached);

    [Benchmark]
    public Task<IDeliveryResult<IDeliveryItemListingResponse<Article>>> HybridHit() => GetItemsAsync(_hybridCached);

    private static Task<IDeliveryResult<IDeliveryItemListingResponse<Article>>> GetItemsAsync(IDeliveryClient client) =>
        client.GetItems<Article>().ExecuteAsync();

    /// <summary>Repeats one article of the listing under new codenames and keeps the linked items as recorded.</summary>
    private byte[] RepeatRoot(byte[] fixture)
    {
        using var stream = new MemoryStream(fixture);
        var listing = JsonNode.Parse(stream)!;
        var template = listing["items"]!.AsArray()
            .Single(static item => (string?)item!["system"]!["codename"] == "coffee_processing_techniques")!;

        listing["items"] = new JsonArray([.. Enumerable.Range(0, Roots).Select(root =>
        {
            var copy = template.DeepClone();
            copy["system"]!["codename"] = $"root_{root}";
            copy["system"]!["id"] = Guid.NewGuid();
            return copy;
        })]);
        listing["pagination"]!["count"] = Roots;

        return JsonSerializer.SerializeToUtf8Bytes(listing);
    }
}
