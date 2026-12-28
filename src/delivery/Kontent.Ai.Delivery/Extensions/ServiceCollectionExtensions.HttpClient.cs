using System.Text.Json;
using Kontent.Ai.Common.Clients;
using Kontent.Ai.Common.Http;
using Kontent.Ai.Common;
using Kontent.Ai.Delivery.Handlers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery;

public static partial class ServiceCollectionExtensions
{
    private static TransportRecipe<DeliveryOptions> Transport(string name) => new(
        HttpClientName: GetHttpClientName(name),
        ResilienceHandlerName: $"delivery_{name}",
        // Read once, when the HTTP client is created. The authentication handler sends every attempt of the
        // SDK's own requests to the endpoint configured at that moment, whatever this address says.
        BaseAddress: options => new Uri(options.GetBaseUrl(), UriKind.Absolute),
        ResilienceEnabled: options => options.EnableResilience,
        Ceiling: (options, defaultPipeline, fallback) =>
            HttpClientTimeouts.Resolve(options.Timeout, options.EnableResilience && defaultPipeline, fallback),
        DefaultPipeline: DefaultResilience.ConfigureReadPipeline,
        AddHandlers: httpClient =>
        {
            httpClient.AddHttpMessageHandler(sp => new TrackingHandler(
                sp.GetService<ILogger<TrackingHandler>>()));

            httpClient.AddHttpMessageHandler(sp => new DeliveryAuthenticationHandler(
                sp.GetRequiredKeyedService<IOptionsAccessor<DeliveryOptions>>(name),
                sp.GetService<ILogger<DeliveryAuthenticationHandler>>()));
        });

    /// <summary>
    /// Creates the Refit settings the Delivery API contract requires.
    /// </summary>
    /// <remarks>
    /// Not consumer-configurable: every value here is load-bearing. The key formatter is what turns
    /// POCO property names into the casing the API expects, and the serializer options carry the
    /// converters for the wire format. The URL resolution leaves the base address's path out of the request,
    /// because the authentication handler adds the path of the endpoint configured at the time.
    /// </remarks>
    private static RefitSettings CreateRefitSettings(JsonSerializerOptions sharedJsonOptions) =>
        new()
        {
            ContentSerializer = new SystemTextJsonContentSerializer(sharedJsonOptions),
            UrlParameterKeyFormatter = new CamelCaseUrlParameterKeyFormatter(),
            UrlResolution = UrlResolutionMode.Rfc3986,
            // ResponseBufferingHandler has read the whole body by then, so a limit would only reject it.
            MaxResponseContentLength = null
        };
}
