using AwesomeAssertions;
using Kontent.Ai.Management.Api;
using Kontent.Ai.Management.Extensions;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;

namespace Kontent.Ai.Management.Tests.Handlers;

/// <summary>
/// How this SDK classifies its endpoints for the shared write pipeline, which is itself pinned by the shared
/// test sources under <c>Testing/Http</c>.
/// </summary>
public class ResiliencePipelineTests
{
    // Probed against the live API: repeating any of these after it succeeded succeeds again. The subscription user
    // calls need a Subscription API key and were not probed.
    private static readonly HashSet<string> PutsThatReplaySafely =
    [
        nameof(IManagementApi.UpsertAssetInternalAsync),
        nameof(IManagementApi.UpdateAssetRenditionInternalAsync),
        nameof(IManagementApi.UpsertContentItemInternalAsync),
        nameof(IManagementApi.UpdateUserRolesInternalAsync),
        nameof(IManagementApi.UpsertLanguageVariantInternalAsync),
        nameof(IManagementApi.UpdatePreviewConfigurationInternalAsync),
        nameof(IManagementApi.ChangeLanguageVariantWorkflowInternalAsync),
        nameof(IManagementApi.SchedulePublishingOfLanguageVariantInternalAsync),
        nameof(IManagementApi.SchedulePublishingAndUnpublishingOfLanguageVariantInternalAsync),
        nameof(IManagementApi.ScheduleUnpublishingOfLanguageVariantInternalAsync),
        nameof(IManagementApi.EnableWebhookInternalAsync),
        nameof(IManagementApi.DisableWebhookInternalAsync),
        nameof(IManagementApi.UpdateWorkflowInternalAsync),
        nameof(ISubscriptionApi.ActivateSubscriptionUserInternalAsync),
        nameof(ISubscriptionApi.DeactivateSubscriptionUserInternalAsync),
    ];

    [Fact]
    public void EveryPut_IsClassifiedForRetry()
    {
        var puts = new[] { typeof(IManagementApi), typeof(ISubscriptionApi) }
            .SelectMany(api => api.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            .Where(method => method.GetCustomAttribute<Refit.HttpMethodAttribute>()?.Method == HttpMethod.Put)
            .Select(method => method.Name)
            .ToList();

        puts.Should().NotBeEmpty();
        puts.Where(name => !ServiceCollectionExtensions.EndpointIdempotency.ContainsKey(name) && !PutsThatReplaySafely.Contains(name))
            .Should().BeEmpty("a PUT the API rejects on repeat must not be retried after a server error");
    }

    [Theory]
    [InlineData("PUT", nameof(IManagementApi.PublishLanguageVariantInternalAsync), 1)]
    [InlineData("POST", nameof(IManagementApi.FilterItemsWithVariantsInternalAsync), 2)]
    public async Task ConfigureDefaultResilience_AppliesTheEndpointExceptions(string method, string endpoint, int expectedAttempts)
    {
        var builder = new ResiliencePipelineBuilder<HttpResponseMessage>();
        ServiceCollectionExtensions.ConfigureDefaultResilience(builder);
        var stub = new StubHandler(attempt => attempt < 2
            ? WithRetryAfter(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable), TimeSpan.Zero)
            : new HttpResponseMessage(HttpStatusCode.OK));
        var invoker = new HttpMessageInvoker(new ResilienceHandler(builder.Build()) { InnerHandler = stub });
        var request = new HttpRequestMessage(HttpMethod.Parse(method), "https://example.test/");
        request.Options.Set(new HttpRequestOptionsKey<string>(Refit.HttpRequestMessageOptions.MethodName), endpoint);

        await invoker.SendAsync(request, CancellationToken.None);

        stub.Attempts.Should().Be(expectedAttempts);
    }

    // The resilience layer re-dispatches the same HttpRequestMessage instance on retry, so the tracking handler's
    // header writes must be idempotent — this pins that a retried request carries exactly one value per header.
    [Fact]
    public async Task TrackingHandler_ThroughResilienceRetries_DoesNotDuplicateHeaders()
    {
        var builder = new ResiliencePipelineBuilder<HttpResponseMessage>();
        ServiceCollectionExtensions.ConfigureDefaultResilience(builder);
        var stub = new StubHandler(attempt => attempt < 3
            ? WithRetryAfter(new HttpResponseMessage(HttpStatusCode.TooManyRequests), TimeSpan.Zero)
            : new HttpResponseMessage(HttpStatusCode.OK));
        var invoker = new HttpMessageInvoker(new ResilienceHandler(builder.Build())
        {
            InnerHandler = new Kontent.Ai.Management.Handlers.TrackingHandler { InnerHandler = stub },
        });
        var request = new HttpRequestMessage(HttpMethod.Get, "https://example.test/");

        await invoker.SendAsync(request, CancellationToken.None);

        stub.Attempts.Should().Be(3);
        request.Headers.GetValues("X-KC-SDKID").Should().HaveCount(1);
    }

    private sealed class StubHandler(Func<int, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public int Attempts { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Attempts++;
            var response = responder(Attempts);
            response.RequestMessage ??= request;
            return Task.FromResult(response);
        }
    }

    private static HttpResponseMessage WithRetryAfter(HttpResponseMessage response, TimeSpan delta)
    {
        response.Headers.RetryAfter = new RetryConditionHeaderValue(delta);
        return response;
    }
}
