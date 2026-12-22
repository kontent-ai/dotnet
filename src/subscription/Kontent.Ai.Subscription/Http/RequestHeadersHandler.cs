using System.Net.Http.Headers;
using Kontent.Ai.Common;
using Kontent.Ai.Common.Http;

namespace Kontent.Ai.Subscription.Http;

/// <summary>
/// Sets the API key and the SDK tracking header on every request.
/// </summary>
internal sealed class RequestHeadersHandler(IOptionsAccessor<SubscriptionOptions> options) : DelegatingHandler
{
    private static readonly string SdkId = SdkTrackingHeaders.ComposeSdkHeaderValue(typeof(RequestHeadersHandler).Assembly);

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.Current.ApiKey);
        request.Headers.SetSdkHeader(SdkId);

        return base.SendAsync(request, cancellationToken);
    }
}
