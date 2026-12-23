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

    private string _apiKey = options.Current.ApiKey;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // The client keeps its address when the options are reloaded, so a key configured together with another
        // endpoint or subscription must not be sent to this one.
        var current = options.Current;
        if (new Uri($"{current.GetBaseAddress()}/").IsBaseOf(request.RequestUri!))
        {
            _apiKey = current.ApiKey;
        }

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        request.Headers.SetSdkHeader(SdkId);

        return base.SendAsync(request, cancellationToken);
    }
}
