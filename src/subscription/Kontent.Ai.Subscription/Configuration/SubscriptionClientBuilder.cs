using Kontent.Ai.Common.Clients;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;

namespace Kontent.Ai.Subscription.Configuration;

internal sealed class SubscriptionClientBuilder(string name, IServiceCollection services, OptionsBuilder<SubscriptionOptions> options)
    : ClientBuilder<SubscriptionOptions>(name, services, options), ISubscriptionClientBuilder
{
    public ISubscriptionClientBuilder TuneRetry(Action<HttpRetryStrategyOptions> configure)
    {
        AddRetryTuning(configure);
        return this;
    }

    public ISubscriptionClientBuilder ConfigureResilience(Action<ResiliencePipelineBuilder<HttpResponseMessage>> configure)
    {
        SetResilience(configure);
        return this;
    }
}
