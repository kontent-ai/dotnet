// Shared source, compiled into each SDK assembly - see src/common/README.md.

namespace Kontent.Ai.Common.Http;

/// <summary>
/// Reads the response body as part of the attempt, so the timeouts, the retries and the caller's token cover it.
/// </summary>
/// <remarks>
/// Refit completes the request at the response headers and reads the body afterwards, when neither
/// <see cref="HttpClient.Timeout"/> nor the resilience pipeline applies any more. A body that stops arriving
/// would then hang the call, and Refit 15 reads an error body without the caller's token too.
/// </remarks>
internal sealed class ResponseBufferingHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

        try
        {
            await response.Content.LoadIntoBufferAsync(cancellationToken).ConfigureAwait(false);
            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }
}
