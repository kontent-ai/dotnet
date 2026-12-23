using System.Net;
using System.Net.Http.Headers;
using Kontent.Ai.Delivery.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Kontent.Ai.Delivery.Benchmarks;

internal static class BenchmarkClient
{
    internal static Task<byte[]> ReadFixtureAsync(string fileName) =>
        File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", fileName));

    internal static IDeliveryClient Create(byte[] response) => Create(response, static _ => { });

    internal static IDeliveryClient CreateWithMemoryCache(byte[] response) =>
        Create(response, static delivery => delivery.UseMemoryCache());

    internal static IDeliveryClient CreateWithHybridCache(byte[] response) =>
        Create(response, static delivery =>
        {
            delivery.Services.AddDistributedMemoryCache();
            delivery.UseHybridCache();
        });

    /// <summary>Fails the setup when a benchmark would measure a failed call.</summary>
    internal static async Task<T> RequireSuccessAsync<T>(Func<Task<IDeliveryResult<T>>> benchmark)
    {
        var result = await benchmark();
        return result.IsSuccess
            ? result.Value
            : throw new InvalidOperationException($"The benchmarked call failed: {result.Error?.Message}", result.Error?.Exception);
    }

    /// <summary>Fills the cache, then fails the setup when the benchmark would measure anything but a hit.</summary>
    internal static async Task RequireCacheHitAsync<T>(Func<Task<IDeliveryResult<T>>> benchmark)
    {
        await RequireSuccessAsync(benchmark);

        var result = await benchmark();
        if (!result.IsSuccess || !result.IsCacheHit)
        {
            throw new InvalidOperationException("The benchmarked call is not a cache hit.");
        }
    }

    private static DeliveryClient Create(byte[] response, Action<IDeliveryClientBuilder> configure) =>
        DeliveryClient.Create(new DeliveryOptions { EnvironmentId = Guid.NewGuid().ToString() }, delivery =>
        {
            delivery.HttpClient.ConfigurePrimaryHttpMessageHandler(() => new FixedResponseHandler(response));
            configure(delivery);
        });

    /// <summary>Answers every request with the same bytes, so the transport adds next to nothing to a measurement.</summary>
    private sealed class FixedResponseHandler(byte[] response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = request,
                Content = new ByteArrayContent(response) { Headers = { ContentType = new MediaTypeHeaderValue("application/json") } },
            });
    }
}
