// Shared source, compiled into each SDK assembly - see src/common/README.md.

// Refit resolves through each consuming project's global usings; see src/common/README.md.

using System.Net;
using Microsoft.Extensions.Http.Resilience;
using Polly;

namespace Kontent.Ai.Common.Http;

/// <summary>
/// The default pipeline of the SDKs that write. Retries are idempotency-aware: HTTP 429 retries every request (it
/// was rejected, not processed), as does a failure to resolve or connect, which sends nothing. Other transient
/// failures - 408/5xx and transport exceptions, where the request may already have been applied - retry idempotent
/// requests only. The HTTP method decides, except for the endpoints a product lists.
/// </summary>
/// <remarks>
/// There is no per-attempt timeout, unlike in <c>DefaultResilience</c>; the product's <c>HttpClient.Timeout</c>
/// bounds each request, retries included.
/// </remarks>
internal static class WriteResilience
{
    private static readonly HttpRequestOptionsKey<string> RefitMethodName = new(HttpRequestMessageOptions.MethodName);

    /// <param name="builder">The pipeline to configure.</param>
    /// <param name="endpointIdempotency">
    /// The endpoints whose idempotency differs from their HTTP method's, by Refit method name.
    /// </param>
    /// <param name="tuneRetry">The consumer's retry tuning.</param>
    internal static void ConfigureWritePipeline(
        ResiliencePipelineBuilder<HttpResponseMessage> builder,
        IReadOnlyDictionary<string, bool> endpointIdempotency,
        Action<HttpRetryStrategyOptions>? tuneRetry = null)
    {
        // No DelayGenerator override: the options' default (ShouldRetryAfterHeader) already honors a server-provided
        // Retry-After in both delta and HTTP-date form, falling back to the backoff below when absent.
        var retry = new HttpRetryStrategyOptions
        {
            MaxRetryAttempts = 3,
            Delay = TimeSpan.FromSeconds(1),
            BackoffType = DelayBackoffType.Exponential,
            UseJitter = true,
            ShouldHandle = args => ValueTask.FromResult(ShouldRetry(args.Outcome, args.Context, endpointIdempotency)),
        };
        tuneRetry?.Invoke(retry);
        builder.AddRetry(retry);
    }

    internal static bool ShouldRetry(
        Outcome<HttpResponseMessage> outcome,
        ResilienceContext context,
        IReadOnlyDictionary<string, bool> endpointIdempotency)
    {
        if (outcome.Result is { } response)
        {
            return !response.IsSuccessStatusCode
                && (response.StatusCode == HttpStatusCode.TooManyRequests
                    || (HttpRetryPredicates.IsRetryableStatusCode(response.StatusCode)
                        && IsRequestIdempotent(context.GetRequestMessage() ?? response.RequestMessage, endpointIdempotency)));
        }

        return HttpRetryPredicates.IsTransientException(outcome.Exception, context.CancellationToken)
            && (NothingWasSent(outcome.Exception) || IsRequestIdempotent(context.GetRequestMessage(), endpointIdempotency));
    }

    // An unknown method - no request message available - is treated as non-idempotent: no retry unless provably safe.
    // DELETE is not idempotent here: the API answers a repeated delete with 404.
    internal static bool IsIdempotent(HttpMethod? method)
        => method == HttpMethod.Get
        || method == HttpMethod.Head
        || method == HttpMethod.Options
        || method == HttpMethod.Put;

    private static bool NothingWasSent(Exception? exception)
        => exception is HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError or HttpRequestError.ConnectionError };

    private static bool IsRequestIdempotent(HttpRequestMessage? request, IReadOnlyDictionary<string, bool> endpointIdempotency)
        => request is not null
        && (request.Options.TryGetValue(RefitMethodName, out var method) && endpointIdempotency.TryGetValue(method, out var idempotent)
            ? idempotent
            : IsIdempotent(request.Method));
}
