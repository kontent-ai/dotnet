using Kontent.Ai.Common.Http;
using Kontent.Ai.Sync.SharedModels;

namespace Kontent.Ai.Sync.Extensions;

// Every path disposes the response. Doing so while the result still carries its headers is safe:
// HttpResponseMessage.Dispose releases the content, not the header collections, and Refit has already
// buffered everything else the result needs - the deserialized Content and the ApiException's
// body-as-string both outlive the message. Without it, every response lingers until finalization.
internal static class RefitApiResponseExtensions
{
    private const string ContinuationHeaderName = "X-Continuation";

    public static ISyncResult<T> ToSyncResult<T>(this IApiResponse<T> apiResponse)
    {
        using (apiResponse)
        {
            RefitResponses.RethrowIfCanceled(apiResponse.Error);

            var url = RefitResponses.RequestUrl(apiResponse) ?? string.Empty;
            var status = RefitResponses.StatusOf(apiResponse);
            var headers = apiResponse.Headers;

            if (!apiResponse.IsSuccessStatusCode)
                return SyncResult<T>.Failure(url, status, BuildError(apiResponse.Error), headers);

            var syncToken = ReadSyncToken(apiResponse);

            // The failure keeps the token the response carried: requesting the same page again fails the same way,
            // so that token is a caller's only way past it short of initializing again.
            if (apiResponse.Content is null)
                return SyncResult<T>.Failure(url, status, UnreadableBody(apiResponse.Error), headers, syncToken);

            return syncToken is null
                ? SyncResult<T>.Failure(url, status, MissingToken(), headers)
                : SyncResult<T>.Success(apiResponse.Content, url, syncToken, status, headers);
        }
    }

    // Initialization: success depends only on the status code and the token, never on a body.
    public static ISyncResult ToSyncResult(this IApiResponse apiResponse)
    {
        using (apiResponse)
        {
            RefitResponses.RethrowIfCanceled(apiResponse.Error);

            var url = RefitResponses.RequestUrl(apiResponse) ?? string.Empty;
            var status = RefitResponses.StatusOf(apiResponse);
            var headers = apiResponse.Headers;

            if (!apiResponse.IsSuccessStatusCode)
                return SyncResult.Failure(url, status, BuildError(apiResponse.Error), headers);

            return ReadSyncToken(apiResponse) is { } syncToken
                ? SyncResult.Success(url, syncToken, status, headers)
                : SyncResult.Failure(url, status, MissingToken(), headers);
        }
    }

    private static Error UnreadableBody(ApiExceptionBase? error) => new()
    {
        Message = error is null
            ? "The Sync API returned a success status but no readable response body."
            : $"The Sync API returned a success status but its response body could not be read: {error.InnerException?.Message ?? error.Message}",
        Exception = error,
    };

    private static Error BuildError(ApiExceptionBase? error)
    {
        var parsed = RefitErrorParsing.Parse<Error>(error);

        return parsed switch
        {
            { Envelope: not null } => parsed.Envelope with { Exception = parsed.Exception },
            { Message: not null } => new Error { Message = parsed.Message, Exception = parsed.Exception },
            _ => new Error(),
        };
    }

    // Every successful response carries a token, and it is the only way to make the next request. A success
    // status without one is the API breaking that contract: a page the caller could read but never continue
    // from is no success, so it is reported as a failure like any other response the SDK cannot use.
    private static Error MissingToken() => new()
    {
        Message = $"The Sync API returned a success status without an {ContinuationHeaderName} header, " +
                  "so synchronization cannot continue from this response.",
    };

    private static string? ReadSyncToken(IApiResponse apiResponse)
    {
        var token = apiResponse.Headers?.TryGetValues(ContinuationHeaderName, out var values) == true
            ? values.FirstOrDefault()
            : null;

        return string.IsNullOrWhiteSpace(token) ? null : token;
    }
}
