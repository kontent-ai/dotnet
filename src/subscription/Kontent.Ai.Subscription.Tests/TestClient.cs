using System.Net;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Subscription.Tests;

/// <summary>
/// Runs the SDK's own registration with a mock as the primary handler. Retries keep their rules but do not wait.
/// </summary>
internal static class TestClient
{
    internal const string SubscriptionId = "9c7b9841-ea99-48a7-a46d-65b2549d6c05";
    internal const string ApiKey = "test-key";
    internal const string BaseUrl = $"https://manage.kontent.ai/v2/subscriptions/{SubscriptionId}";
    internal const string DatacentersUrl = $"{BaseUrl}/datacenters";

    internal static SubscriptionOptions Options() => new() { SubscriptionId = SubscriptionId, ApiKey = ApiKey };

    internal static SubscriptionClient Create(HttpMessageHandler http, Action<ISubscriptionClientBuilder>? configure = null)
        => SubscriptionClient.Create(Options(), subscription =>
        {
            UseHandler(subscription, http);
            configure?.Invoke(subscription);
        });

    internal static void UseHandler(ISubscriptionClientBuilder subscription, HttpMessageHandler http)
    {
        subscription.HttpClient.ConfigurePrimaryHttpMessageHandler(() => http);
        subscription.TuneRetry(retry => retry.Delay = TimeSpan.Zero);
    }

    internal static MockedRequest RespondJson(this MockedRequest request, HttpStatusCode status, string body)
        => request.Respond(status, "application/json", body);
}
