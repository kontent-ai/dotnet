using System.IO.Pipelines;
using System.Net;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace Kontent.Ai.Management.Tests.Handlers;

/// <summary>
/// Pins that the client reads the response body inside its timeout and retries. Refit reads it after both.
/// </summary>
public sealed class ResponseBodyTimeoutTests
{
    private static readonly TimeSpan TestLimit = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task StalledBody_IsAFailedResultWhenTheTimeoutExpires(HttpStatusCode status)
    {
        using var client = CreateClient(new StubHandler(() => Stalled(status)), TimeSpan.FromMilliseconds(200));

        var result = await client.GetEnvironmentInformationAsync().WaitAsync(TestLimit);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(default(HttpStatusCode));
    }

    [Theory]
    [InlineData(HttpStatusCode.OK)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task StalledBody_ThrowsWhenTheCallerCancels(HttpStatusCode status)
    {
        using var client = CreateClient(new StubHandler(() => Stalled(status)));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        var call = () => client.GetEnvironmentInformationAsync(cancellation.Token).WaitAsync(TestLimit);

        await call.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task InterruptedBody_IsRetriedForARead()
    {
        var handler = new StubHandler(Interrupted);
        using var client = CreateClient(handler);

        var result = await client.GetEnvironmentInformationAsync().WaitAsync(TestLimit);

        result.IsSuccess.Should().BeFalse();
        handler.Attempts.Should().Be(4);
    }

    // The status line arrived, so the API may have applied the write.
    [Fact]
    public async Task InterruptedBody_IsNotRetriedForAWrite()
    {
        var handler = new StubHandler(Interrupted);
        using var client = CreateClient(handler);

        var result = await client.DeleteTaxonomyGroupAsync(Reference.ByCodename("group")).WaitAsync(TestLimit);

        result.IsSuccess.Should().BeFalse();
        handler.Attempts.Should().Be(1);
    }

    private static ManagementClient CreateClient(StubHandler handler, TimeSpan? timeout = null) => ManagementClient.Create(management =>
    {
        management.Options.Configure(options =>
        {
            options.EnvironmentId = Guid.NewGuid().ToString();
            options.ApiKey = "key";
            options.Timeout = timeout ?? options.Timeout;
        });
        management.HttpClient.ConfigurePrimaryHttpMessageHandler(() => handler);
        management.TuneRetry(retry => retry.Delay = TimeSpan.Zero);
    });

    private static HttpResponseMessage Stalled(HttpStatusCode status) =>
        new(status) { Content = new StreamContent(new Pipe().Reader.AsStream()) };

    private static HttpResponseMessage Interrupted()
    {
        var pipe = new Pipe();
        pipe.Writer.Complete(new IOException("The connection was closed."));
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(pipe.Reader.AsStream()) };
    }

    private sealed class StubHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Attempts { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Attempts++;
            var response = respond();
            response.RequestMessage = request;
            return Task.FromResult(response);
        }
    }
}
