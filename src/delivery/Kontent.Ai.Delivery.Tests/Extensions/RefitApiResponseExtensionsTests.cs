using System.Net;
using Kontent.Ai.Delivery.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Refit;

namespace Kontent.Ai.Delivery.Tests.Extensions;

public class RefitApiResponseExtensionsTests
{
    [Fact]
    public void ToDeliveryResult_TransportFailure_ReportsItsCause()
    {
        using var apiResponse = CreateTransportFailure();

        var result = apiResponse.ToDeliveryResult(NullLogger.Instance);

        Assert.False(result.IsSuccess);
        Assert.IsType<HttpRequestException>(result.Error?.Exception?.InnerException);
        Assert.Equal("No such host is known.", result.Error.Message);
    }

    [Fact]
    public void ToDeliveryResult_SuccessfulResponse_DisposesTheResponse()
    {
        var content = new DisposalTrackingContent();
        using var httpResponse = CreateHttpResponse(content);
        httpResponse.Headers.TryAddWithoutValidation("X-Stale-Content", "1");
        var apiResponse = new ApiResponse<string>(httpResponse, "payload", new RefitSettings());

        var result = apiResponse.ToDeliveryResult(NullLogger.Instance);

        Assert.True(content.Disposed);
        // Headers survive disposal, which is what lets the result keep carrying them.
        Assert.True(result.HasStaleContent);
    }

    [Fact]
    public void ToDeliveryResult_FailedResponse_DisposesTheResponse()
    {
        // A transport failure rather than an ApiException: ApiException.Create buffers the body and
        // disposes the content itself, which would mask whether the mapping disposes the response.
        var content = new DisposalTrackingContent();
        var apiResponse = CreateTransportFailure(content);

        apiResponse.ToDeliveryResult(NullLogger.Instance);

        Assert.True(content.Disposed);
    }

    private static HttpResponseMessage CreateHttpResponse(HttpContent? content) => new(HttpStatusCode.OK)
    {
        Content = content,
        RequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://deliver.kontent.ai/test")
    };

    private static ApiResponse<string> CreateTransportFailure(HttpContent? content = null)
    {
        var settings = new RefitSettings();
        return new ApiResponse<string>(
            CreateHttpResponse(content),
            null,
            settings,
            new ApiRequestException("request failed", new HttpRequestMessage(), HttpMethod.Get, settings,
                new HttpRequestException("No such host is known.")));
    }

    private sealed class DisposalTrackingContent : HttpContent
    {
        public bool Disposed { get; private set; }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => Task.CompletedTask;

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return true;
        }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }
}
