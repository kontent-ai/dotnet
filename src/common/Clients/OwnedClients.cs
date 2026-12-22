// Shared source, compiled into each SDK assembly - see src/common/README.md.

using Microsoft.Extensions.DependencyInjection;

namespace Kontent.Ai.Common.Clients;

/// <summary>
/// Builds a client without a container of the consumer's own: the product's registration runs in a private
/// one.
/// </summary>
internal static class OwnedClients
{
    /// <summary>
    /// Runs <paramref name="register"/> in a private container and draws the client from it.
    /// </summary>
    /// <param name="register">The product's own registration.</param>
    /// <param name="createClient">
    /// Creates the client and hands it the provider to own. When it throws, the provider is disposed here.
    /// </param>
    internal static TClient Create<TClient>(Action<IServiceCollection> register, Func<ServiceProvider, TClient> createClient)
    {
        var services = new ServiceCollection();
        register(services);

        // ValidateOnBuild checks every registration can be constructed; ValidateOnStart needs a host,
        // which this path does not have. The options themselves are validated when first read.
        var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        try
        {
            return createClient(provider);
        }
        catch
        {
            provider.Dispose();
            throw;
        }
    }
}
