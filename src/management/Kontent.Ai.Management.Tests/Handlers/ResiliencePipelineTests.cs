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
/// The composed default pipeline and its idempotency rule. The shared predicates it is built from are
/// pinned by the shared test sources under <c>Testing/Http</c>.
/// </summary>
public class ResiliencePipelineTests
{
    // Retry-After handling is deliberately left to HttpRetryStrategyOptions' built-in ShouldRetryAfterHeader default
    // (it honors both delta and HTTP-date forms); these pin that the default pipeline actually applies it.
    [Fact]
    public async Task ConfigureDefaultResilience_HonorsRetryAfterDeltaForm()
    {
        var (invoker, stub) = CreateDefaultResilienceInvoker(attempt => attempt < 2
            ? WithRetryAfter(new HttpResponseMessage(HttpStatusCode.TooManyRequests), TimeSpan.Zero)
            : new HttpResponseMessage(HttpStatusCode.OK));

        var response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://example.test/"), CancellationToken.None);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stub.Attempts.Should().Be(2);
    }

    [Fact]
    public async Task ConfigureDefaultResilience_HonorsRetryAfterDateForm()
    {
        // A date in the past resolves to a zero delay — the retry happens immediately instead of stalling the test.
        var (invoker, stub) = CreateDefaultResilienceInvoker(attempt => attempt < 2
            ? WithRetryAfterDate(new HttpResponseMessage(HttpStatusCode.TooManyRequests), DateTimeOffset.UtcNow.AddSeconds(-30))
            : new HttpResponseMessage(HttpStatusCode.OK));

        var response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://example.test/"), CancellationToken.None);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stub.Attempts.Should().Be(2);
    }

    [Theory]
    [InlineData("GET", true)]
    [InlineData("HEAD", true)]
    [InlineData("OPTIONS", true)]
    [InlineData("PUT", true)]
    [InlineData("DELETE", false)]
    [InlineData("POST", false)]
    [InlineData("PATCH", false)]
    public void IsIdempotent_MatchesExpected(string method, bool expected)
    {
        ServiceCollectionExtensions.IsIdempotent(HttpMethod.Parse(method)).Should().Be(expected);
    }

    // Probed against the live API: repeating any of these after it succeeded succeeds again. The subscription calls
    // need a Subscription API key and were not probed; the project ones follow the backend contract, where a repeated
    // rename returns 200 and archiving or restoring a project already in that state returns 204.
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
        nameof(ISubscriptionApi.UpdateSubscriptionProjectInternalAsync),
        nameof(ISubscriptionApi.ArchiveSubscriptionProjectInternalAsync),
        nameof(ISubscriptionApi.RestoreSubscriptionProjectInternalAsync),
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

    [Fact]
    public void IsIdempotent_UnknownMethod_IsNotIdempotent()
    {
        ServiceCollectionExtensions.IsIdempotent(null).Should().BeFalse();
    }

    // ----- ShouldRetry: idempotency-aware retry decisions --------------------------------------------------------

    [Theory]
    [InlineData("GET", HttpStatusCode.InternalServerError, true)]
    [InlineData("PUT", HttpStatusCode.ServiceUnavailable, true)]
    [InlineData("POST", HttpStatusCode.InternalServerError, false)]
    [InlineData("PATCH", HttpStatusCode.ServiceUnavailable, false)]
    [InlineData("POST", HttpStatusCode.TooManyRequests, true)]  // 429 was rejected, not processed — safe for any method
    [InlineData("PATCH", HttpStatusCode.TooManyRequests, true)]
    [InlineData("GET", HttpStatusCode.BadRequest, false)]
    public void ShouldRetry_Response_HonorsMethodIdempotency(string method, HttpStatusCode statusCode, bool expected)
    {
        var response = new HttpResponseMessage(statusCode)
        {
            RequestMessage = new HttpRequestMessage(HttpMethod.Parse(method), "https://example.test/"),
        };

        InvokeShouldRetry(Outcome.FromResult(response), request: null).Should().Be(expected);
    }

    [Fact]
    public void ShouldRetry_RequestReplacedByAHandler_StillClassifiesByTheOriginalEndpoint()
    {
        var original = new HttpRequestMessage(HttpMethod.Put, "https://example.test/");
        original.Options.Set(
            new HttpRequestOptionsKey<string>(Refit.HttpRequestMessageOptions.MethodName),
            nameof(IManagementApi.PublishLanguageVariantInternalAsync));
        var response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            RequestMessage = new HttpRequestMessage(HttpMethod.Put, "https://example.test/"),
        };

        InvokeShouldRetry(Outcome.FromResult(response), original).Should().BeFalse();
    }

    [Fact]
    public void ShouldRetry_TransientException_IdempotentMethod_Retries()
    {
        var request = new HttpRequestMessage(HttpMethod.Put, "https://example.test/");

        InvokeShouldRetry(Outcome.FromException<HttpResponseMessage>(new HttpRequestException()), request)
            .Should().BeTrue();
    }

    [Fact]
    public void ShouldRetry_TransientException_PostMethod_DoesNotRetry()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "https://example.test/");

        InvokeShouldRetry(Outcome.FromException<HttpResponseMessage>(new HttpRequestException()), request)
            .Should().BeFalse();
    }

    [Fact]
    public void ShouldRetry_TransientException_NoRequestMessage_DoesNotRetry()
    {
        InvokeShouldRetry(Outcome.FromException<HttpResponseMessage>(new HttpRequestException()), request: null)
            .Should().BeFalse();
    }

    [Fact]
    public async Task ConfigureDefaultResilience_RetriesOnTransientStatusCode()
    {
        var builder = new ResiliencePipelineBuilder<HttpResponseMessage>();
        ServiceCollectionExtensions.ConfigureDefaultResilience(builder);
        var pipeline = builder.Build();

        var attempts = 0;
        var response = await pipeline.ExecuteAsync(_ =>
        {
            attempts++;
            return attempts < 2
                ? ValueTask.FromResult(WithRetryAfter(new HttpResponseMessage(HttpStatusCode.TooManyRequests), TimeSpan.Zero))
                : ValueTask.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        attempts.Should().Be(2);
    }

    [Fact]
    public async Task ConfigureDefaultResilience_DoesNotRetryOnNonRetryableStatusCode()
    {
        var builder = new ResiliencePipelineBuilder<HttpResponseMessage>();
        ServiceCollectionExtensions.ConfigureDefaultResilience(builder);
        var pipeline = builder.Build();

        var attempts = 0;
        var response = await pipeline.ExecuteAsync(_ =>
        {
            attempts++;
            return ValueTask.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        attempts.Should().Be(1);
    }

    [Fact]
    public async Task ConfigureDefaultResilience_GivesUpAfterMaxAttempts()
    {
        var builder = new ResiliencePipelineBuilder<HttpResponseMessage>();
        ServiceCollectionExtensions.ConfigureDefaultResilience(builder);
        var pipeline = builder.Build();

        var attempts = 0;
        var response = await pipeline.ExecuteAsync(_ =>
        {
            attempts++;
            return ValueTask.FromResult(WithRetryAfter(new HttpResponseMessage(HttpStatusCode.TooManyRequests), TimeSpan.Zero));
        });

        // 1 initial + 3 retries = 4 total attempts, then surfaces the final failure.
        attempts.Should().Be(4);
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    // ----- Through ResilienceHandler: the production handler shape (request message flows via the context) --------

    [Fact]
    public async Task DefaultResilience_ThroughHandler_Get503_Retries()
    {
        var (invoker, stub) = CreateDefaultResilienceInvoker(attempt => attempt < 2
            ? WithRetryAfter(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable), TimeSpan.Zero)
            : new HttpResponseMessage(HttpStatusCode.OK));

        var response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://example.test/"), CancellationToken.None);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stub.Attempts.Should().Be(2);
    }

    [Fact]
    public async Task DefaultResilience_ThroughHandler_Post503_DoesNotRetry()
    {
        var (invoker, stub) = CreateDefaultResilienceInvoker(_ =>
            WithRetryAfter(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable), TimeSpan.Zero));

        var response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Post, "https://example.test/"), CancellationToken.None);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        stub.Attempts.Should().Be(1);
    }

    [Fact]
    public async Task DefaultResilience_ThroughHandler_Post429_Retries()
    {
        var (invoker, stub) = CreateDefaultResilienceInvoker(attempt => attempt < 2
            ? WithRetryAfter(new HttpResponseMessage(HttpStatusCode.TooManyRequests), TimeSpan.Zero)
            : new HttpResponseMessage(HttpStatusCode.OK));

        var response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Post, "https://example.test/"), CancellationToken.None);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stub.Attempts.Should().Be(2);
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

    private static (HttpMessageInvoker Invoker, StubHandler Stub) CreateDefaultResilienceInvoker(Func<int, HttpResponseMessage> responder)
    {
        var builder = new ResiliencePipelineBuilder<HttpResponseMessage>();
        ServiceCollectionExtensions.ConfigureDefaultResilience(builder);
        var stub = new StubHandler(responder);
        return (new HttpMessageInvoker(new ResilienceHandler(builder.Build()) { InnerHandler = stub }), stub);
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

    private static HttpResponseMessage WithRetryAfterDate(HttpResponseMessage response, DateTimeOffset date)
    {
        response.Headers.RetryAfter = new RetryConditionHeaderValue(date);
        return response;
    }

    private static bool InvokeShouldRetry(Outcome<HttpResponseMessage> outcome, HttpRequestMessage? request)
    {
        var context = ResilienceContextPool.Shared.Get();
        try
        {
            if (request is not null)
            {
                context.SetRequestMessage(request);
            }
            return ServiceCollectionExtensions.ShouldRetry(outcome, context);
        }
        finally
        {
            ResilienceContextPool.Shared.Return(context);
        }
    }

}
