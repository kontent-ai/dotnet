// Shared test source, compiled into each test assembly - see src/testing/README.md.

using System.Net;
using System.Net.Http.Headers;
using AwesomeAssertions;
using Kontent.Ai.Common.Http;
using Microsoft.Extensions.Http.Resilience;
using Polly;

namespace Kontent.Ai.Testing.Http;

/// <summary>
/// Pins the composed write pipeline and its idempotency rule in every product that compiles
/// <see cref="WriteResilience"/>. Which endpoints a product exempts stays in that product's tests.
/// </summary>
public class WriteResilienceTests
{
    private static readonly Dictionary<string, bool> NoExceptions = [];

    // Retry-After handling is deliberately left to HttpRetryStrategyOptions' built-in ShouldRetryAfterHeader default
    // (it honors both delta and HTTP-date forms); these pin that the default pipeline actually applies it.
    [Fact]
    public async Task ConfigureWritePipeline_HonorsRetryAfterDeltaForm()
    {
        var delays = new List<TimeSpan>();
        var (invoker, _) = CreateInvoker(attempt => attempt < 2
            ? WithRetryAfter(new HttpResponseMessage(HttpStatusCode.TooManyRequests), TimeSpan.Zero)
            : new HttpResponseMessage(HttpStatusCode.OK), delays);

        var response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://example.test/"), CancellationToken.None);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        delays.Should().Equal(TimeSpan.Zero);
    }

    [Fact]
    public async Task ConfigureWritePipeline_HonorsRetryAfterDateForm()
    {
        // A date in the past resolves to a zero delay, so the test does not wait.
        var delays = new List<TimeSpan>();
        var (invoker, _) = CreateInvoker(attempt => attempt < 2
            ? WithRetryAfterDate(new HttpResponseMessage(HttpStatusCode.TooManyRequests), DateTimeOffset.UtcNow.AddSeconds(-30))
            : new HttpResponseMessage(HttpStatusCode.OK), delays);

        var response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://example.test/"), CancellationToken.None);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        delays.Should().Equal(TimeSpan.Zero);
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
        WriteResilience.IsIdempotent(HttpMethod.Parse(method)).Should().Be(expected);
    }

    [Fact]
    public void IsIdempotent_UnknownMethod_IsNotIdempotent()
    {
        WriteResilience.IsIdempotent(null).Should().BeFalse();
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
    public async Task ConfigureWritePipeline_RetriesOnTransientStatusCode()
    {
        var builder = new ResiliencePipelineBuilder<HttpResponseMessage>();
        WriteResilience.ConfigureWritePipeline(builder, NoExceptions);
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
    public async Task ConfigureWritePipeline_DoesNotRetryOnNonRetryableStatusCode()
    {
        var builder = new ResiliencePipelineBuilder<HttpResponseMessage>();
        WriteResilience.ConfigureWritePipeline(builder, NoExceptions);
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
    public async Task ConfigureWritePipeline_GivesUpAfterMaxAttempts()
    {
        var builder = new ResiliencePipelineBuilder<HttpResponseMessage>();
        WriteResilience.ConfigureWritePipeline(builder, NoExceptions);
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
    public async Task WritePipeline_ThroughHandler_Get503_Retries()
    {
        var (invoker, stub) = CreateInvoker(attempt => attempt < 2
            ? WithRetryAfter(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable), TimeSpan.Zero)
            : new HttpResponseMessage(HttpStatusCode.OK));

        var response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://example.test/"), CancellationToken.None);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stub.Attempts.Should().Be(2);
    }

    [Fact]
    public async Task WritePipeline_ThroughHandler_Post503_DoesNotRetry()
    {
        var (invoker, stub) = CreateInvoker(_ =>
            WithRetryAfter(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable), TimeSpan.Zero));

        var response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Post, "https://example.test/"), CancellationToken.None);

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        stub.Attempts.Should().Be(1);
    }

    [Fact]
    public async Task WritePipeline_ThroughHandler_Post429_Retries()
    {
        var (invoker, stub) = CreateInvoker(attempt => attempt < 2
            ? WithRetryAfter(new HttpResponseMessage(HttpStatusCode.TooManyRequests), TimeSpan.Zero)
            : new HttpResponseMessage(HttpStatusCode.OK));

        var response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Post, "https://example.test/"), CancellationToken.None);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        stub.Attempts.Should().Be(2);
    }

    [Fact]
    public void ShouldRetry_RequestReplacedByAHandler_StillClassifiesByTheOriginalEndpoint()
    {
        var original = new HttpRequestMessage(HttpMethod.Put, "https://example.test/");
        original.Options.Set(
            new HttpRequestOptionsKey<string>(Refit.HttpRequestMessageOptions.MethodName),
            "PublishAsync");
        var response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            RequestMessage = new HttpRequestMessage(HttpMethod.Put, "https://example.test/"),
        };

        InvokeShouldRetry(Outcome.FromResult(response), original, new Dictionary<string, bool> { ["PublishAsync"] = false })
            .Should().BeFalse();
    }

    [Fact]
    public void ShouldRetry_EndpointListedAsIdempotent_RetriesDespiteItsMethod()
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "https://example.test/");
        request.Options.Set(new HttpRequestOptionsKey<string>(Refit.HttpRequestMessageOptions.MethodName), "FilterAsync");
        var response = new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

        InvokeShouldRetry(Outcome.FromResult(response), request, new Dictionary<string, bool> { ["FilterAsync"] = true })
            .Should().BeTrue();
    }

    [Theory]
    [InlineData(HttpRequestError.NameResolutionError)]
    [InlineData(HttpRequestError.ConnectionError)]
    public void ShouldRetry_NothingWasSent_RetriesAnyMethod(HttpRequestError error)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "https://example.test/");

        InvokeShouldRetry(Outcome.FromException<HttpResponseMessage>(new HttpRequestException(error)), request)
            .Should().BeTrue();
    }

    private static (HttpMessageInvoker Invoker, StubHandler Stub) CreateInvoker(
        Func<int, HttpResponseMessage> responder,
        List<TimeSpan>? retryDelays = null)
    {
        var builder = new ResiliencePipelineBuilder<HttpResponseMessage>();
        WriteResilience.ConfigureWritePipeline(builder, NoExceptions, retry => retry.OnRetry = args =>
        {
            retryDelays?.Add(args.RetryDelay);
            return ValueTask.CompletedTask;
        });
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

    private static bool InvokeShouldRetry(
        Outcome<HttpResponseMessage> outcome,
        HttpRequestMessage? request,
        IReadOnlyDictionary<string, bool>? endpointIdempotency = null)
    {
        var context = ResilienceContextPool.Shared.Get();
        try
        {
            if (request is not null)
            {
                context.SetRequestMessage(request);
            }
            return WriteResilience.ShouldRetry(outcome, context, endpointIdempotency ?? NoExceptions);
        }
        finally
        {
            ResilienceContextPool.Shared.Return(context);
        }
    }
}
