using Kontent.Ai.Common;

namespace Kontent.Ai.Delivery.Caching;

// The manager can be resolved before the client, on the other side of a configuration reload.
internal sealed record CacheEnvironment(string Id);

internal sealed class QueryCache(
    IDeliveryCacheManager manager,
    CacheEnvironment environment,
    IOptionsAccessor<DeliveryOptions> options)
{
    internal IDeliveryCacheManager Manager => manager;

    internal DeliveryOptions? GetCacheableOptions()
    {
        var current = options.Current;
        return !current.UsePreviewApi && current.EnvironmentId == environment.Id ? current : null;
    }
}
