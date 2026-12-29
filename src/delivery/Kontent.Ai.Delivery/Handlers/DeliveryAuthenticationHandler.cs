using System.Net.Http.Headers;
using Kontent.Ai.Common;

namespace Kontent.Ai.Delivery.Handlers;

/// <summary>
/// Sends the SDK's own requests to the configured endpoint and environment, with the API key.
/// </summary>
internal sealed class DeliveryAuthenticationHandler(IOptionsAccessor<DeliveryOptions> optionsAccessor) : DelegatingHandler
{
    internal const string CachedOptionsName = "Kontent.Ai.Delivery.CachedOptions";
    private static readonly HttpRequestOptionsKey<DeliveryOptions> CachedOptions = new(CachedOptionsName);
    private static readonly HttpRequestOptionsKey<Type> RefitInterface = new(HttpRequestMessageOptions.InterfaceType);
    private static readonly HttpRequestOptionsKey<Uri> RefitUri = new("Kontent.Ai.Delivery.RefitUri");

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // An application can send requests of its own through this HTTP client, to any host. They never get the key.
        DeliveryOptions? options = null;
        if (request.Options.TryGetValue(RefitInterface, out var refitInterface) && refitInterface == typeof(IDeliveryApi))
        {
            // A cache fill must use the options that admitted it, including on retries and eager refresh.
            options = request.Options.TryGetValue(CachedOptions, out var snapshot) ? snapshot : optionsAccessor.Current;
            SetTarget(request, options);
        }

        var apiKey = options?.GetApiKey();
        request.Headers.Authorization = string.IsNullOrWhiteSpace(apiKey) ? null : new AuthenticationHeaderValue("Bearer", apiKey);

        return base.SendAsync(request, cancellationToken);
    }

    private static void SetTarget(HttpRequestMessage request, DeliveryOptions options)
    {
        // Every attempt starts from the URI Refit built. The request's own URI holds the previous attempt's
        // endpoint and environment, or the target of a redirect.
        if (!request.Options.TryGetValue(RefitUri, out var refitUri))
        {
            refitUri = request.RequestUri!;
            request.Options.Set(RefitUri, refitUri);
        }

        var endpoint = new Uri(options.GetBaseUrl(), UriKind.Absolute);
        var path = endpoint.AbsolutePath.TrimEnd('/') + refitUri.AbsolutePath;

        // A configured endpoint may already start with the environment ID.
        var environmentPrefix = $"/{options.EnvironmentId}";
        var injectEnvironment = !path.StartsWith($"{environmentPrefix}/", StringComparison.OrdinalIgnoreCase);

        request.RequestUri = new UriBuilder(endpoint)
        {
            Path = injectEnvironment ? environmentPrefix + path : path,
            Query = refitUri.Query
        }.Uri;
    }
}
