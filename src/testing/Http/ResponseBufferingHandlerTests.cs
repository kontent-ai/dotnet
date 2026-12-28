// Shared test source, compiled into each test assembly - see src/testing/README.md.

using System.IO.Pipelines;
using System.Net;
using AwesomeAssertions;
using Kontent.Ai.Common.Http;
using Refit;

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

        var send = invoker.SendAsync(CreateRequest(typeof(ISdkApi)), CancellationToken.None);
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

        var send = () => invoker.SendAsync(CreateRequest(typeof(ISdkApi)), cancellation.Token)
            .WaitAsync(TimeSpan.FromSeconds(10));

        await send.Should().ThrowAsync<OperationCanceledException>();
        response.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public async Task SendAsync_InterruptedErrorBody_KeepsTheStatusAndHeaders()
    {
        var content = Interrupted();
        using var interrupted = new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Headers = { { "Retry-After", "7" } },
            Content = content,
        };
        using var invoker = CreateInvoker(interrupted);

        using var response = await invoker.SendAsync(CreateRequest(typeof(ISdkApi)), CancellationToken.None);

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter!.Delta.Should().Be(TimeSpan.FromSeconds(7));
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();

        var readInterrupted = () => content.ReadAsStringAsync();
        await readInterrupted.Should().ThrowAsync<ObjectDisposedException>();
    }

    [Fact]
    public async Task SendAsync_InterruptedSuccessBody_ThrowsAndDisposesTheResponse()
    {
        using var response = new TrackedResponse { Content = Interrupted() };
        using var invoker = CreateInvoker(response);

        var send = () => invoker.SendAsync(CreateRequest(typeof(ISdkApi)), CancellationToken.None);

        await send.Should().ThrowAsync<Exception>();
        response.IsDisposed.Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(typeof(IApplicationApi))]
    public async Task SendAsync_RequestOfTheApplication_ReturnsBeforeTheBodyArrives(Type? refitInterface)
    {
        var body = new Pipe();
        using var invoker = CreateInvoker(new HttpResponseMessage { Content = new StreamContent(body.Reader.AsStream()) });

        using var response = await invoker.SendAsync(CreateRequest(refitInterface), CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(10));

        await body.Writer.WriteAsync("body"u8.ToArray());
        await body.Writer.CompleteAsync();
        (await response.Content.ReadAsStringAsync()).Should().Be("body");
    }

    private interface ISdkApi;

    private interface IApplicationApi;

    private static HttpRequestMessage CreateRequest(Type? refitInterface)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
        if (refitInterface is not null)
        {
            request.Options.Set(new HttpRequestOptionsKey<Type>(HttpRequestMessageOptions.InterfaceType), refitInterface);
        }

        return request;
    }

    private static StreamContent Interrupted()
    {
        var pipe = new Pipe();
        pipe.Writer.Complete(new IOException("The connection was closed."));
        return new StreamContent(pipe.Reader.AsStream());
    }

    private static HttpMessageInvoker CreateInvoker(HttpResponseMessage response) =>
        new(new ResponseBufferingHandler(typeof(ISdkApi)) { InnerHandler = new FixedResponseHandler(response) });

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
