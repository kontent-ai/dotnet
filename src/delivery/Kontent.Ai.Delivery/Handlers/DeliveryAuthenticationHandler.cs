using System.Net.Http.Headers;
using Kontent.Ai.Common;
using Kontent.Ai.Delivery.Logging;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Handlers;

/// <summary>
/// Sends the SDK's own requests to the configured endpoint and environment, with the API key.
/// </summary>
internal sealed class DeliveryAuthenticationHandler(
    IOptionsAccessor<DeliveryOptions> optionsAccessor,
    ILogger<DeliveryAuthenticationHandler>? logger = null) : DelegatingHandler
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
        if (options is null || string.IsNullOrWhiteSpace(apiKey))
        {
            request.Headers.Authorization = null;
            if (logger is not null)
                LoggerMessages.HttpAuthCleared(logger);
        }
        else
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            if (logger is not null)
                LoggerMessages.HttpAuthSet(logger, options.UsePreviewApi ? "Preview" : "SecureAccess", options.EnvironmentId);
        }

        return base.SendAsync(request, cancellationToken);
    }

    private void SetTarget(HttpRequestMessage request, DeliveryOptions options)
    {
        // Every attempt starts from the URI Refit built. The request's own URI holds the previous attempt's
        // endpoint and environment, or the target of a redirect.
        var previousUri = request.RequestUri!;
        if (!request.Options.TryGetValue(RefitUri, out var refitUri))
        {
            refitUri = previousUri;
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

        if (logger is null || request.RequestUri == previousUri)
            return;

        if (!previousUri.Host.Equals(endpoint.Host, StringComparison.OrdinalIgnoreCase))
            LoggerMessages.HttpEndpointRewritten(logger, previousUri.Host, endpoint.Host);
        if (injectEnvironment)
            LoggerMessages.HttpEnvironmentIdInjected(logger, options.EnvironmentId);
    }
}
