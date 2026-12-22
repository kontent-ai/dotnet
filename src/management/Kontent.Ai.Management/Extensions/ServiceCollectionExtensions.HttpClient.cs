using Kontent.Ai.Common.Clients;
using Kontent.Ai.Common.Http;
using Kontent.Ai.Common;
using Kontent.Ai.Management.Api;
using Kontent.Ai.Management.Configuration;
using Kontent.Ai.Management.Handlers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;

namespace Kontent.Ai.Management.Extensions;

public static partial class ServiceCollectionExtensions
{
    /// <summary>
    /// One scope's transport. Diverges from Delivery and Sync in two documented ways: the ceiling is always the
    /// configured <see cref="ManagementOptions.Timeout"/>, since no per-attempt timeout is installed, and the
    /// default pipeline is the idempotency-aware one below.
    /// </summary>
    private static TransportRecipe<ManagementOptions> Transport<T>(string httpClientName, string clientName, Func<ManagementOptions, string> scopePath) => new(
        HttpClientName: httpClientName,
        ResilienceHandlerName: $"management_{typeof(T).Name}_{clientName}",
        BaseAddress: options => options.ScopedEndpoint(scopePath(options)),
        ResilienceEnabled: options => options.EnableResilience,
        Ceiling: (options, _, _) => options.Timeout,
        DefaultPipeline: ConfigureDefaultResilience,
        AddHandlers: httpClient =>
        {
            httpClient.AddHttpMessageHandler(_ => new TrackingHandler());
            httpClient.AddHttpMessageHandler(sp => new ManagementAuthenticationHandler(
                new MonitorBackedOptionsAccessor<ManagementOptions>(
                    sp.GetRequiredService<IOptionsMonitor<ManagementOptions>>(),
                    clientName)));
        });

    /// <summary>
    /// Resolves the API clients a standalone <see cref="ManagementClient"/> uses from a provider the caller
    /// assembled - the same keyed clients the container path resolves - and hands the provider back as the
    /// resource the client owns. Takes ownership of <paramref name="provider"/> even when construction fails.
    /// </summary>
    internal static (IManagementApi? Api, ISubscriptionApi? SubscriptionApi, IDisposable OwnedResources) CreateOwnedApis(
        ServiceProvider provider,
        string name)
    {
        try
        {
            var (api, subscriptionApi) = ResolveApis(provider, name);
            return (api, subscriptionApi, provider);
        }
        catch
        {
            provider.Dispose();
            throw;
        }
    }

    /// <summary>
    /// The shared write pipeline with this API's exceptions to the by-method rule. <see cref="ManagementOptions.Timeout"/>
    /// bounds each request, retries included.
    /// </summary>
    internal static void ConfigureDefaultResilience(
        ResiliencePipelineBuilder<HttpResponseMessage> builder,
        Action<HttpRetryStrategyOptions>? tuneRetry = null)
        => WriteResilience.ConfigureWritePipeline(builder, EndpointIdempotency, tuneRetry);

    // Verified against the live API: a repeated publish, new version, immediate unpublish, cancellation or
    // mark-as-production fails, while filter and bulk get only read.
    internal static readonly Dictionary<string, bool> EndpointIdempotency = new()
    {
        [nameof(IManagementApi.PublishLanguageVariantInternalAsync)] = false,
        [nameof(IManagementApi.CreateNewVersionOfLanguageVariantInternalAsync)] = false,
        [nameof(IManagementApi.UnpublishLanguageVariantInternalAsync)] = false,
        [nameof(IManagementApi.CancelPublishingOfLanguageVariantInternalAsync)] = false,
        [nameof(IManagementApi.CancelUnpublishingOfLanguageVariantInternalAsync)] = false,
        [nameof(IManagementApi.MarkEnvironmentAsProductionInternalAsync)] = false,
        [nameof(IManagementApi.FilterItemsWithVariantsInternalAsync)] = true,
        [nameof(IManagementApi.BulkGetItemsWithVariantsInternalAsync)] = true,
    };
}
