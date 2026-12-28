// Shared source, compiled into each SDK assembly - see src/common/README.md.

// Refit resolves through each consuming project's global usings; see src/common/README.md.

namespace Kontent.Ai.Common.Http;

/// <summary>
/// Reads the response body as part of the attempt, so the timeouts, the retries and the caller's token cover it.
/// </summary>
/// <remarks>
/// Refit completes the request at the response headers and reads the body afterwards, when neither
/// <see cref="HttpClient.Timeout"/> nor the resilience pipeline applies any more. A body that stops arriving
/// would then hang the call, and Refit 15 reads an error body without the caller's token too.
/// </remarks>
/// <param name="refitInterface">
/// The SDK's own API. An application can send requests of its own through this HTTP client, and may stream those.
/// </param>
internal sealed class ResponseBufferingHandler(Type refitInterface) : DelegatingHandler
{
    private static readonly HttpRequestOptionsKey<Type> RefitInterface = new(HttpRequestMessageOptions.InterfaceType);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

        if (!request.Options.TryGetValue(RefitInterface, out var requestInterface) || requestInterface != refitInterface)
        {
            return response;
        }

        try
        {
            await response.Content.LoadIntoBufferAsync(cancellationToken).ConfigureAwait(false);
            return response;
        }
        catch (Exception exception) when (!response.IsSuccessStatusCode
            && !cancellationToken.IsCancellationRequested
            && !FatalExceptions.IsFatal(exception))
        {
            // The status and the headers are an answer without the body: a 404 is not an outage, a 429 is safe to retry.
            response.Content.Dispose();
            response.Content = new ByteArrayContent([]);
            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }
}
