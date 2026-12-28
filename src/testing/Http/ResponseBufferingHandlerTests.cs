// Shared test source, compiled into each test assembly - see src/testing/README.md.

using System.IO.Pipelines;
using AwesomeAssertions;
using Kontent.Ai.Common.Http;
using Refit;

namespace Kontent.Ai.Testing.Http;

/// <summary>
/// Pins which requests the handler leaves alone. The Delivery and Management tests pin what it does to the SDK's own.
/// </summary>
public class ResponseBufferingHandlerTests
{
    [Theory]
    [InlineData(null)]
    [InlineData(typeof(IApplicationApi))]
    public async Task SendAsync_RequestOfTheApplication_ReturnsBeforeTheBodyArrives(Type? refitInterface)
    {
        var body = new Pipe();
        var sent = new HttpResponseMessage { Content = new StreamContent(body.Reader.AsStream()) };
        using var invoker = new HttpMessageInvoker(
            new ResponseBufferingHandler(typeof(ISdkApi)) { InnerHandler = new FixedResponseHandler(sent) });
        var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");
        if (refitInterface is not null)
        {
            request.Options.Set(new HttpRequestOptionsKey<Type>(HttpRequestMessageOptions.InterfaceType), refitInterface);
        }

        using var response = await invoker.SendAsync(request, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        await body.Writer.WriteAsync("body"u8.ToArray());
        await body.Writer.CompleteAsync();
        (await response.Content.ReadAsStringAsync()).Should().Be("body");
    }

    private interface ISdkApi;

    private interface IApplicationApi;

    private sealed class FixedResponseHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(response);
    }
}
