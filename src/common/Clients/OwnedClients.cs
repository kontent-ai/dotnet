// Shared source, compiled into each SDK assembly - see src/common/README.md.

using Microsoft.Extensions.DependencyInjection;

namespace Kontent.Ai.Common.Clients;

internal static class OwnedClients
{
    /// <summary>
    /// Runs <paramref name="register"/> in a private container and creates the client from it. The client owns
    /// the container from then on; when <paramref name="createClient"/> throws, it is disposed here.
    /// </summary>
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
