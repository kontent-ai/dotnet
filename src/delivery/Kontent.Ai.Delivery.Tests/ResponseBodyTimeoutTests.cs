using System.IO.Pipelines;
using System.Net;
using System.Text;
using AwesomeAssertions;
using Kontent.Ai.Delivery.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests;

/// <summary>
/// Pins that the client reads the response body inside its timeouts and retries. Refit reads it after both.
/// </summary>
public sealed class ResponseBodyTimeoutTests : IDisposable
{
    private static readonly TimeSpan TestLimit = TimeSpan.FromSeconds(10);

    private readonly MockHttpMessageHandler _http = new();

    public void Dispose() => _http.Dispose();

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task StalledBody_IsAFailedResultWhenTheTimeoutExpires(HttpStatusCode status)
    {
        _http.When("*").Respond(_ => Stalled(status));
        using var client = CreateClient(options => options.Timeout = TimeSpan.FromMilliseconds(200));

        var result = await client.GetLanguages().ExecuteAsync().WaitAsync(TestLimit);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(default(HttpStatusCode));
    }

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task StalledBody_ThrowsWhenTheCallerCancels(HttpStatusCode status)
    {
        _http.When("*").Respond(_ => Stalled(status));
        using var client = CreateClient();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        var call = () => client.GetLanguages().ExecuteAsync(cancellation.Token).WaitAsync(TestLimit);

        await call.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task InterruptedBody_IsRetried()
    {
        var attempts = 0;
        _http.When("*").Respond(_ => ++attempts == 1 ? Interrupted() : Complete());
        using var client = CreateClient();

        var result = await client.GetLanguages().ExecuteAsync().WaitAsync(TestLimit);

        result.IsSuccess.Should().BeTrue();
        attempts.Should().Be(2);
    }

    private DeliveryClient CreateClient(Action<DeliveryOptions>? configureOptions = null) => DeliveryClient.Create(delivery =>
    {
        delivery.Options.Configure(options =>
        {
            options.EnvironmentId = Guid.NewGuid().ToString();
            configureOptions?.Invoke(options);
        });
        delivery.HttpClient.ConfigurePrimaryHttpMessageHandler(() => _http);
        delivery.TuneRetry(retry => retry.Delay = TimeSpan.Zero);
    });

    private static HttpResponseMessage Stalled(HttpStatusCode status) =>
        new(status) { Content = new StreamContent(new Pipe().Reader.AsStream()) };

    private static HttpResponseMessage Interrupted()
    {
        var pipe = new Pipe();
        pipe.Writer.Complete(new IOException("The connection was closed."));
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(pipe.Reader.AsStream()) };
    }

    private static HttpResponseMessage Complete() => new(HttpStatusCode.OK)
    {
        Content = new StringContent(
            """{"languages":[],"pagination":{"skip":0,"limit":0,"count":0,"next_page":""}}""", Encoding.UTF8, "application/json"),
    };
}
