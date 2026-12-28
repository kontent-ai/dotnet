using System.Net;
using Kontent.Ai.Common.Http;

namespace Kontent.Ai.Management.Extensions;

/// <summary>
/// Maps Refit <see cref="IApiResponse"/> values onto <see cref="IManagementResult"/>.
/// </summary>
internal static class RefitApiResponseExtensions
{
    public static async Task<IManagementResult<T>> ToManagementResultAsync<T>(this Task<IApiResponse<T>> responseTask) =>
        (await responseTask.ConfigureAwait(false)).ToManagementResult();

    public static async Task<IManagementResult<TValue>> ToManagementResultAsync<TResponse, TValue>(
        this Task<IApiResponse<TResponse>> responseTask,
        Func<TResponse, TValue> selector) =>
        (await responseTask.ConfigureAwait(false)).ToManagementResult(selector);

    public static async Task<IManagementResult> ToManagementResultAsync(this Task<IApiResponse> responseTask) =>
        (await responseTask.ConfigureAwait(false)).ToManagementResult();

    public static IManagementResult<T> ToManagementResult<T>(this IApiResponse<T> response) =>
        response.ToManagementResult(static value => value);

    // Disposing here is safe: Refit has already buffered everything the result keeps, the deserialized content
    // and the error body.
    public static IManagementResult<TValue> ToManagementResult<TResponse, TValue>(
        this IApiResponse<TResponse> response,
        Func<TResponse, TValue> selector)
    {
        using (response)
        {
            RefitResponses.RethrowIfCanceled(response.Error);

            var status = RefitResponses.StatusOf(response);
            var url = RefitResponses.RequestUrl(response);

            if (!response.IsSuccessStatusCode)
                return ManagementResult<TValue>.Failure(BuildError(response.Error), status, url);

            return response.Content is { } content
                ? ManagementResult<TValue>.Success(selector(content), status, url)
                : ManagementResult<TValue>.Failure(UnreadableBody(status, response.Error), status, url);
        }
    }

    public static IManagementResult ToManagementResult(this IApiResponse response)
    {
        using (response)
        {
            RefitResponses.RethrowIfCanceled(response.Error);

            var status = RefitResponses.StatusOf(response);
            var url = RefitResponses.RequestUrl(response);

            return response.IsSuccessStatusCode
                ? ManagementResult.Success(status, url)
                : ManagementResult.Failure(BuildError(response.Error), status, url);
        }
    }

    private static Error UnreadableBody(HttpStatusCode status, ApiExceptionBase? error) => new()
    {
        Message = error is null
            ? $"The request succeeded ({(int)status}), but the response carried no value."
            : $"The request succeeded ({(int)status}), but its response could not be read: {error.InnerException?.Message ?? error.Message}",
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
}
