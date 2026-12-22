using Kontent.Ai.Common;
using Kontent.Ai.Common.Clients;
using Kontent.Ai.Common.Http;
using Kontent.Ai.Subscription.Api;
using Kontent.Ai.Subscription.Configuration;
using Kontent.Ai.Subscription.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Kontent.Ai.Subscription;

/// <summary>
/// Registers Kontent.ai Subscription clients.
/// </summary>
public static class ServiceCollectionExtensions
{
    // When either of these stops halfway, the API answers a repeat with success but does not finish the work.
    internal static readonly Dictionary<string, bool> EndpointIdempotency = new()
    {
        [nameof(ISubscriptionApi.ArchiveProjectAsync)] = false,
        [nameof(ISubscriptionApi.RestoreProjectAsync)] = false,
    };

    /// <summary>
    /// Registers the default Subscription client.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Configures the client: its options, HTTP client and resilience.</param>
    /// <returns>The service collection for chaining.</returns>
    /// <exception cref="InvalidOperationException">A default client is already registered.</exception>
    public static IServiceCollection AddSubscriptionClient(this IServiceCollection services, Action<ISubscriptionClientBuilder> configure)
        => services.AddSubscriptionClient(NamedClients.Default, configure);

    /// <summary>
    /// Registers the default Subscription client from a pre-built options instance.
    /// </summary>
    /// <remarks>
    /// The values are copied when the container first builds the client's options. Later changes to the instance do
    /// not reach the client.
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <param name="options">The options to copy.</param>
    /// <param name="configure">Configures the client further, after the options are copied.</param>
    /// <returns>The service collection for chaining.</returns>
    /// <exception cref="InvalidOperationException">A default client is already registered.</exception>
    public static IServiceCollection AddSubscriptionClient(
        this IServiceCollection services,
        SubscriptionOptions options,
        Action<ISubscriptionClientBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        return services.AddSubscriptionClient(NamedClients.Default, subscription =>
        {
            subscription.Options.Configure(target => OptionsCopier<SubscriptionOptions>.Copy(options, target));
            configure?.Invoke(subscription);
        });
    }

    /// <summary>
    /// Registers a named Subscription client, resolvable through <see cref="ISubscriptionClientFactory"/> or as a
    /// keyed service under <paramref name="name"/>.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="name">The client's name. Must be unique among the Subscription clients.</param>
    /// <param name="configure">Configures the client: its options, HTTP client and resilience.</param>
    /// <returns>The service collection for chaining.</returns>
    /// <exception cref="InvalidOperationException">A client with the same name is already registered.</exception>
    public static IServiceCollection AddSubscriptionClient(
        this IServiceCollection services,
        string name,
        Action<ISubscriptionClientBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);

        var builder = ClientRegistration.AddClient<SubscriptionOptions, ISubscriptionClient, SubscriptionClientBuilder>(
            services,
            name,
            "subscription client",
            httpClientName: null,
            static (name, services, options) => new SubscriptionClientBuilder(name, services, options));

        builder.HttpClient = ClientRegistration.AddTransport<SubscriptionOptions, ISubscriptionApi>(
            builder,
            Transport(name),
            RefitSettingsProvider.Create());

        ClientRegistration.AddClientServices<ISubscriptionClient, ISubscriptionClientFactory, SubscriptionClientFactory>(
            services,
            name,
            static (provider, key) => new SubscriptionClient(provider.GetRequiredKeyedService<ISubscriptionApi>(key)));

        configure(builder);
        return services;
    }

    private static TransportRecipe<SubscriptionOptions> Transport(string name) => new(
        HttpClientName: $"Kontent.Ai.Subscription.HttpClient.{name}",
        ResilienceHandlerName: $"subscription_{name}",
        BaseAddress: options => options.GetBaseAddress(),
        ResilienceEnabled: options => options.EnableResilience,
        Ceiling: (options, _, _) => options.Timeout,
        DefaultPipeline: (pipeline, tuneRetry) => WriteResilience.ConfigureWritePipeline(pipeline, EndpointIdempotency, tuneRetry),
        AddHandlers: httpClient => httpClient.AddHttpMessageHandler(provider => new RequestHeadersHandler(
            new MonitorBackedOptionsAccessor<SubscriptionOptions>(
                provider.GetRequiredService<IOptionsMonitor<SubscriptionOptions>>(),
                name))));
}
