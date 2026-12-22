using Kontent.Ai.Common;

namespace Kontent.Ai.Subscription.Configuration;

internal sealed class SubscriptionClientFactory(IServiceProvider serviceProvider) : ISubscriptionClientFactory
{
    public ISubscriptionClient Get() => Get(NamedClients.Default);

    public ISubscriptionClient Get(string name)
        => KeyedClients.Resolve<ISubscriptionClient>(serviceProvider, name, "subscription client", "AddSubscriptionClient");
}
