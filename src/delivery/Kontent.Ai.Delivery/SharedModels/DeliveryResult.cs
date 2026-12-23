using System.Net;
using System.Net.Http.Headers;
using Kontent.Ai.Common;

namespace Kontent.Ai.Delivery.SharedModels;

/// <summary>
/// Concrete implementation of <see cref="IDeliveryResult{T}"/>.
/// </summary>
/// <typeparam name="T">The type of the result value.</typeparam>
internal sealed class DeliveryResult<T> : IDeliveryResult<T>
{
    /// <inheritdoc/>
    public T Value { get; }

    /// <inheritdoc/>
    public bool IsSuccess { get; }

    /// <inheritdoc/>
    public IError? Error { get; }

    /// <inheritdoc/>
    public HttpStatusCode StatusCode { get; }

    /// <inheritdoc/>
    public bool HasStaleContent { get; }

    /// <inheritdoc/>
    public string? RequestUrl { get; }

    /// <inheritdoc/>
    public HttpResponseHeaders? ResponseHeaders { get; }

    /// <inheritdoc/>
    public ResponseSource ResponseSource { get; }

    /// <inheritdoc/>
    public bool IsCacheHit => ResponseSource is ResponseSource.Cache or ResponseSource.FailSafe;

    /// <inheritdoc/>
    public IReadOnlyList<string>? DependencyKeys { get; }

    /// <summary>
    /// Creates a successful result from an API response.
    /// </summary>
    internal DeliveryResult(
        T value,
        string? requestUrl,
        HttpStatusCode statusCode,
        bool hasStaleContent,
        HttpResponseHeaders? responseHeaders,
        ResponseSource responseSource,
        IReadOnlyList<string>? dependencyKeys = null)
    {
        Value = value;
        IsSuccess = true;
        StatusCode = statusCode;
        HasStaleContent = hasStaleContent;
        RequestUrl = requestUrl;
        ResponseHeaders = responseHeaders;
        ResponseSource = responseSource;
        DependencyKeys = dependencyKeys;
    }

    /// <summary>
    /// Creates a successful result from SDK cache.
    /// </summary>
    internal DeliveryResult(
        T value,
        ResponseSource responseSource,
        IReadOnlyList<string>? dependencyKeys = null)
    {
        Value = value;
        IsSuccess = true;
        StatusCode = HttpStatusCode.OK;
        HasStaleContent = false;
        RequestUrl = null;
        ResponseHeaders = null;
        ResponseSource = responseSource;
        DependencyKeys = dependencyKeys;
    }

    /// <summary>
    /// Creates a failed result.
    /// </summary>
    internal DeliveryResult(
        string requestUrl,
        HttpStatusCode statusCode,
        IError? error,
        HttpResponseHeaders? responseHeaders,
        ResponseSource responseSource = ResponseSource.Origin,
        IReadOnlyList<string>? dependencyKeys = null)
    {
        Value = default!;
        IsSuccess = false;
        Error = error;
        StatusCode = statusCode;
        HasStaleContent = false;
        RequestUrl = requestUrl;
        ResponseHeaders = responseHeaders;
        ResponseSource = responseSource;
        DependencyKeys = dependencyKeys;
    }
}

/// <summary>
/// Factory methods for creating <see cref="IDeliveryResult{T}"/> instances.
/// </summary>
internal static class DeliveryResult
{
    /// <summary>
    /// Creates a successful result from an API response.
    /// </summary>
    public static IDeliveryResult<T> Success<T>(
        T value,
        string requestUrl,
        HttpStatusCode statusCode,
        bool hasStaleContent,
        HttpResponseHeaders? responseHeaders,
        ResponseSource responseSource,
        IReadOnlyList<string>? dependencyKeys = null)
    => new DeliveryResult<T>(
        value,
        requestUrl,
        statusCode,
        hasStaleContent,
        responseHeaders,
        responseSource,
        dependencyKeys);

    /// <summary>
    /// Creates a successful result by projecting metadata from another delivery result.
    /// </summary>
    public static IDeliveryResult<TOut> SuccessFrom<TOut, TIn>(
        TOut value,
        IDeliveryResult<TIn> source,
        IReadOnlyList<string>? dependencyKeys = null)
    {
        ArgumentNullException.ThrowIfNull(source);

        return Success(
            value,
            source.RequestUrl ?? string.Empty,
            source.StatusCode,
            source.HasStaleContent,
            source.ResponseHeaders,
            source.ResponseSource,
            dependencyKeys);
    }

    /// <summary>
    /// Creates a successful result from SDK cache.
    /// </summary>
    public static IDeliveryResult<T> CacheHit<T>(
        T value,
        IReadOnlyList<string>? dependencyKeys = null)
    => new DeliveryResult<T>(value, ResponseSource.Cache, dependencyKeys);

    /// <summary>
    /// Creates a successful result from SDK cache fail-safe (stale data served after factory failure).
    /// </summary>
    public static IDeliveryResult<T> FailSafeHit<T>(
        T value,
        IReadOnlyList<string>? dependencyKeys = null)
    => new DeliveryResult<T>(value, ResponseSource.FailSafe, dependencyKeys);

    /// <summary>
    /// Creates a failed result.
    /// </summary>
    public static IDeliveryResult<T> Failure<T>(
        string requestUrl,
        HttpStatusCode statusCode,
        IError? error,
        HttpResponseHeaders? responseHeaders = null,
        ResponseSource responseSource = ResponseSource.Origin)
    => new DeliveryResult<T>(requestUrl, statusCode, error, responseHeaders, responseSource);

    /// <summary>
    /// Creates a failed result by projecting failure metadata from another delivery result.
    /// </summary>
    public static IDeliveryResult<TOut> FailureFrom<TOut, TIn>(IDeliveryResult<TIn> source)
    {
        ArgumentNullException.ThrowIfNull(source);

        return Failure<TOut>(
            source.RequestUrl ?? string.Empty,
            source.StatusCode,
            source.Error,
            source.ResponseHeaders,
            source.ResponseSource);
    }

    /// <summary>
    /// Projects the value of a successful result and carries everything else across. The source's dependency keys
    /// are kept unless <paramref name="dependencyKeys"/> replaces them.
    /// </summary>
    public static IDeliveryResult<TOut> Map<TIn, TOut>(
        this IDeliveryResult<TIn> source,
        Func<TIn, TOut> select,
        IReadOnlyList<string>? dependencyKeys = null)
        => source.IsSuccess ? With(source, select(source.Value), dependencyKeys ?? source.DependencyKeys) : FailureFrom<TOut, TIn>(source);

    /// <summary>
    /// <see cref="Map"/> for hydration, which runs the application's models. What it throws becomes a failed result that
    /// keeps the status and headers of the response, as for a body that cannot be deserialized. Cancellation is still thrown.
    /// </summary>
    public static async Task<IDeliveryResult<TOut>> HydrateAsync<TIn, TOut>(
        this IDeliveryResult<TIn> source,
        Func<TIn, CancellationToken, ValueTask<TOut>> hydrate,
        CancellationToken cancellationToken,
        IReadOnlyList<string>? dependencyKeys = null)
    {
        if (!source.IsSuccess)
            return FailureFrom<TOut, TIn>(source);

        try
        {
            var value = await hydrate(source.Value, cancellationToken).ConfigureAwait(false);
            return With(source, value, dependencyKeys ?? source.DependencyKeys);
        }
        catch (Exception ex) when (ex is not OperationCanceledException && !FatalExceptions.IsFatal(ex))
        {
            return Failure<TOut>(
                source.RequestUrl ?? string.Empty,
                source.StatusCode,
                new Error { Message = $"The content could not be mapped to its model. {ex.Message}", Exception = ex },
                source.ResponseHeaders,
                source.ResponseSource);
        }
    }

    /// <summary>
    /// Sets the dependency keys of a successful result.
    /// </summary>
    public static IDeliveryResult<T> WithDependencies<T>(this IDeliveryResult<T> source, Func<T, IReadOnlyList<string>> dependencies)
        => source.IsSuccess ? With(source, source.Value, dependencies(source.Value)) : source;

    private static DeliveryResult<TOut> With<TIn, TOut>(IDeliveryResult<TIn> source, TOut value, IReadOnlyList<string>? dependencyKeys)
        => new(value, source.RequestUrl, source.StatusCode, source.HasStaleContent, source.ResponseHeaders, source.ResponseSource, dependencyKeys);
}
