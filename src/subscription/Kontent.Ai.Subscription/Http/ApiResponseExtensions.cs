using Kontent.Ai.Common.Http;

namespace Kontent.Ai.Subscription.Http;

/// <summary>
/// Maps Refit responses onto <see cref="SubscriptionResult"/> and <see cref="SubscriptionResult{T}"/>.
/// </summary>
internal static class ApiResponseExtensions
{
    internal static Task<SubscriptionResult<T>> ToResultAsync<T>(this Task<IApiResponse<T>> request)
        where T : notnull
        => request.ToResultAsync(static value => value);

    internal static async Task<SubscriptionResult<T>> ToResultAsync<TResponse, T>(
        this Task<IApiResponse<TResponse>> request,
        Func<TResponse, T> selectValue)
        where T : notnull
    {
        using var response = await request.ConfigureAwait(false);
        RefitResponses.RethrowIfCanceled(response.Error);

        var requestUrl = RefitResponses.RequestUrl(response);

        return response is { IsSuccessStatusCode: true, Content: { } content }
            ? SubscriptionResult<T>.Success(selectValue(content), response.StatusCode, requestUrl)
            : SubscriptionResult<T>.Failure(await ReadErrorAsync(response).ConfigureAwait(false), response.StatusCode, requestUrl);
    }

    internal static async Task<SubscriptionResult> ToResultAsync(this Task<IApiResponse> request)
    {
        using var response = await request.ConfigureAwait(false);
        RefitResponses.RethrowIfCanceled(response.Error);

        var requestUrl = RefitResponses.RequestUrl(response);

        return response.IsSuccessStatusCode
            ? SubscriptionResult.Success(response.StatusCode, requestUrl)
            : SubscriptionResult.Failure(await ReadErrorAsync(response).ConfigureAwait(false), response.StatusCode, requestUrl);
    }

    private static async Task<SubscriptionError> ReadErrorAsync(IApiResponse response)
    {
        if (response.IsSuccessStatusCode)
        {
            var reason = response.Error is { } error
                ? $"its response could not be read: {error.InnerException?.Message ?? error.Message}"
                : "the response carried no value.";
            var created = response.Headers?.Location is { } location ? $" Created: {location}" : "";

            return new SubscriptionError
            {
                Message = $"The request succeeded ({(int?)response.StatusCode}), but {reason}{created}",
                Exception = response.Error,
            };
        }

        var (envelope, message, exception) = await RefitErrorParsing.ParseAsync<SubscriptionError>(response.Error).ConfigureAwait(false);

        return (envelope ?? new SubscriptionError { Message = message ?? "Unknown error." }) with { Exception = exception };
    }
}
