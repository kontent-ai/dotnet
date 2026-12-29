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
    public T Value { get; init; } = default!;

    /// <inheritdoc/>
    public bool IsSuccess { get; init; }

    /// <inheritdoc/>
    public IError? Error { get; init; }

    /// <inheritdoc/>
    public HttpStatusCode StatusCode { get; init; }

    /// <inheritdoc/>
    public bool HasStaleContent { get; init; }

    /// <inheritdoc/>
    public string? RequestUrl { get; init; }

    /// <inheritdoc/>
    public HttpResponseHeaders? ResponseHeaders { get; init; }

    /// <inheritdoc/>
    public ResponseSource ResponseSource { get; init; }

    /// <inheritdoc/>
    public bool IsCacheHit => ResponseSource is ResponseSource.Cache or ResponseSource.FailSafe;

    /// <inheritdoc/>
    public IReadOnlyList<string>? DependencyKeys { get; init; }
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
        string? requestUrl,
        HttpStatusCode statusCode,
        bool hasStaleContent,
        HttpResponseHeaders? responseHeaders,
        ResponseSource responseSource,
        IReadOnlyList<string>? dependencyKeys = null)
        => new DeliveryResult<T>
        {
            Value = value,
            IsSuccess = true,
            RequestUrl = requestUrl,
            StatusCode = statusCode,
            HasStaleContent = hasStaleContent,
            ResponseHeaders = responseHeaders,
            ResponseSource = responseSource,
            DependencyKeys = dependencyKeys,
        };

    /// <summary>
    /// Creates a successful result from the SDK cache.
    /// </summary>
    public static IDeliveryResult<T> Cached<T>(T value, ResponseSource responseSource, IReadOnlyList<string>? dependencyKeys)
        => Success(value, null, HttpStatusCode.OK, false, null, responseSource, dependencyKeys);

    /// <summary>
    /// Creates a failed result.
    /// </summary>
    public static IDeliveryResult<T> Failure<T>(
        string requestUrl,
        HttpStatusCode statusCode,
        IError? error,
        HttpResponseHeaders? responseHeaders = null,
        ResponseSource responseSource = ResponseSource.Origin)
        => new DeliveryResult<T>
        {
            RequestUrl = requestUrl,
            StatusCode = statusCode,
            Error = error,
            ResponseHeaders = responseHeaders,
            ResponseSource = responseSource,
        };

    /// <summary>
    /// Creates a failed result with the response metadata of another result, and its error unless
    /// <paramref name="error"/> replaces it.
    /// </summary>
    public static IDeliveryResult<TOut> FailureFrom<TOut, TIn>(IDeliveryResult<TIn> source, IError? error = null)
        => Failure<TOut>(
            source.RequestUrl ?? string.Empty,
            source.StatusCode,
            error ?? source.Error,
            source.ResponseHeaders,
            source.ResponseSource);

    /// <summary>
    /// Projects the value of a successful result and carries everything else across.
    /// </summary>
    public static IDeliveryResult<TOut> Map<TIn, TOut>(this IDeliveryResult<TIn> source, Func<TIn, TOut> select)
        => source.IsSuccess ? SuccessFrom(source, select(source.Value), source.DependencyKeys) : FailureFrom<TOut, TIn>(source);

    /// <summary>
    /// <see cref="Map"/> for hydration, which runs the application's models. What it throws becomes a failed result that
    /// keeps the status and headers of the response, as for a body that cannot be deserialized. Cancellation is still thrown.
    /// The source's dependency keys are kept unless <paramref name="dependencyKeys"/> replaces them.
    /// </summary>
    public static IDeliveryResult<TOut> Hydrate<TIn, TOut>(
        this IDeliveryResult<TIn> source,
        Func<TIn, CancellationToken, TOut> hydrate,
        CancellationToken cancellationToken,
        IReadOnlyList<string>? dependencyKeys = null)
    {
        if (!source.IsSuccess)
            return FailureFrom<TOut, TIn>(source);

        try
        {
            return SuccessFrom(source, hydrate(source.Value, cancellationToken), dependencyKeys ?? source.DependencyKeys);
        }
        catch (Exception ex) when (ex is not OperationCanceledException && !FatalExceptions.IsFatal(ex))
        {
            return FailureFrom<TOut, TIn>(
                source,
                new Error { Message = $"The content could not be mapped to its model. {ex.Message}", Exception = ex });
        }
    }

    /// <summary>
    /// Sets the dependency keys of a successful result.
    /// </summary>
    public static IDeliveryResult<T> WithDependencies<T>(this IDeliveryResult<T> source, Func<T, IReadOnlyList<string>> dependencies)
        => source.IsSuccess ? SuccessFrom(source, source.Value, dependencies(source.Value)) : source;

    private static IDeliveryResult<TOut> SuccessFrom<TIn, TOut>(IDeliveryResult<TIn> source, TOut value, IReadOnlyList<string>? dependencyKeys)
        => Success(value, source.RequestUrl, source.StatusCode, source.HasStaleContent, source.ResponseHeaders, source.ResponseSource, dependencyKeys);
}
