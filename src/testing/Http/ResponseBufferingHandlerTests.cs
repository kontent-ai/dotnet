// Shared test source, compiled into each test assembly - see src/testing/README.md.

using System.IO.Pipelines;
using AwesomeAssertions;
using Kontent.Ai.Common.Http;

namespace Kontent.Ai.Testing.Http;

/// <summary>
/// Pins what the handler does to one response. Each product's own tests pin that its registration installs it
/// inside the timeouts and the retries.
/// </summary>
public class ResponseBufferingHandlerTests
{
    [Fact]
    public async Task SendAsync_ReturnsTheResponseWithItsBodyRead()
    {
        var pipe = new Pipe();
        using var invoker = CreateInvoker(new HttpResponseMessage { Content = new StreamContent(pipe.Reader.AsStream()) });

        var send = invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://example.test/"), CancellationToken.None);
        await pipe.Writer.WriteAsync("body"u8.ToArray());
        send.IsCompleted.Should().BeFalse();
        await pipe.Writer.CompleteAsync();

        using var response = await send;
        (await response.Content.ReadAsStringAsync()).Should().Be("body");
    }

    [Fact]
    public async Task SendAsync_CanceledWhileTheBodyStalls_ThrowsAndDisposesTheResponse()
    {
        using var response = new TrackedResponse { Content = new StreamContent(new Pipe().Reader.AsStream()) };
        using var invoker = CreateInvoker(response);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        var send = () => invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://example.test/"), cancellation.Token)
            .WaitAsync(TimeSpan.FromSeconds(10));

        await send.Should().ThrowAsync<OperationCanceledException>();
        response.IsDisposed.Should().BeTrue();
    }

    private static HttpMessageInvoker CreateInvoker(HttpResponseMessage response) =>
        new(new ResponseBufferingHandler { InnerHandler = new FixedResponseHandler(response) });

    private sealed class TrackedResponse : HttpResponseMessage
    {
        public bool IsDisposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class FixedResponseHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(response);
    }
}
