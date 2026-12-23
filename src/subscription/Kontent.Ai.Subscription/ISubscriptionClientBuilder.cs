using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Polly;

namespace Kontent.Ai.Subscription;

/// <summary>
/// Configures one Subscription client while it is being registered: the argument to
/// <c>services.AddSubscriptionClient(...)</c> and to <see cref="SubscriptionClient.Create(Action{ISubscriptionClientBuilder})"/>.
/// </summary>
/// <remarks>
/// The SDK's own setup has already run when the builder is handed over, so everything configured here applies on
/// top of it.
/// </remarks>
public interface ISubscriptionClientBuilder
{
    /// <summary>The client's name; the key it is registered under.</summary>
    string Name { get; }

    /// <summary>The service collection the client is being registered in.</summary>
    IServiceCollection Services { get; }

    /// <summary>The client's options.</summary>
    OptionsBuilder<SubscriptionOptions> Options { get; }

    /// <summary>The named HTTP client the requests are sent through.</summary>
    IHttpClientBuilder HttpClient { get; }

    /// <summary>
    /// Tunes the default retry options before the SDK assembles the pipeline. Settings the callback leaves alone
    /// keep their SDK defaults.
    /// </summary>
    /// <remarks>
    /// Callbacks run in registration order. They have no effect when <see cref="SubscriptionOptions.EnableResilience"/>
    /// is <c>false</c> or <see cref="ConfigureResilience"/> replaces the pipeline. Replacing <c>ShouldHandle</c>
    /// replaces the rule that keeps requests which are not safe to repeat from being sent twice.
    /// </remarks>
    /// <param name="configure">Configures the initialized default retry options.</param>
    /// <returns>This builder.</returns>
    ISubscriptionClientBuilder TuneRetry(Action<HttpRetryStrategyOptions> configure);

    /// <summary>
    /// Replaces the default resilience pipeline. Has no effect when <see cref="SubscriptionOptions.EnableResilience"/>
    /// is <c>false</c>.
    /// </summary>
    /// <param name="configure">Builds the replacement pipeline.</param>
    /// <returns>This builder.</returns>
    ISubscriptionClientBuilder ConfigureResilience(Action<ResiliencePipelineBuilder<HttpResponseMessage>> configure);
}
