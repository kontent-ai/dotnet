using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace Kontent.Ai.Subscription;

/// <summary>
/// The outcome of a call that returns no value.
/// </summary>
public sealed class SubscriptionResult
{
    private SubscriptionResult(SubscriptionError? error, HttpStatusCode? statusCode, string? requestUrl)
    {
        Error = error;
        StatusCode = statusCode;
        RequestUrl = requestUrl;
    }

    /// <summary>Whether the call succeeded. When <c>false</c>, <see cref="Error"/> says why.</summary>
    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Error is null;

    /// <summary>Why the call failed. <c>null</c> on success.</summary>
    public SubscriptionError? Error { get; }

    /// <summary>The HTTP status of the response. <c>null</c> when none arrived.</summary>
    public HttpStatusCode? StatusCode { get; }

    /// <summary>The request URL, when known.</summary>
    public string? RequestUrl { get; }

    /// <summary>
    /// Throws when the call failed.
    /// </summary>
    /// <exception cref="SubscriptionException">The call failed.</exception>
    public void EnsureSuccess()
    {
        if (!IsSuccess)
        {
            throw new SubscriptionException(Error, StatusCode, RequestUrl);
        }
    }

    /// <summary>
    /// Creates a successful result, for example to fake <see cref="ISubscriptionClient"/> in a test.
    /// </summary>
    /// <param name="statusCode">The HTTP status. The client only ever reports a 2xx here.</param>
    /// <param name="requestUrl">The request URL.</param>
    public static SubscriptionResult Success(HttpStatusCode? statusCode = null, string? requestUrl = null)
        => new(null, statusCode, requestUrl);

    /// <summary>
    /// Creates a failed result, for example to fake <see cref="ISubscriptionClient"/> in a test.
    /// </summary>
    /// <param name="error">Why the call failed.</param>
    /// <param name="statusCode">The HTTP status, or <c>null</c> when no response arrived.</param>
    /// <param name="requestUrl">The request URL.</param>
    public static SubscriptionResult Failure(SubscriptionError error, HttpStatusCode? statusCode = null, string? requestUrl = null)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new(error, statusCode, requestUrl);
    }
}

/// <summary>
/// The outcome of a call that returns a value.
/// </summary>
/// <typeparam name="T">The type of the value.</typeparam>
public sealed class SubscriptionResult<T> where T : notnull
{
    private SubscriptionResult(T? value, SubscriptionError? error, HttpStatusCode? statusCode, string? requestUrl)
    {
        Value = value;
        Error = error;
        StatusCode = statusCode;
        RequestUrl = requestUrl;
    }

    /// <summary>
    /// Whether the call succeeded. When <c>true</c>, <see cref="Value"/> is set; when <c>false</c>, <see cref="Error"/>
    /// says why.
    /// </summary>
    [MemberNotNullWhen(true, nameof(Value))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Error is null;

    /// <summary>The returned value. The type's default on failure.</summary>
    public T? Value { get; }

    /// <summary>Why the call failed. <c>null</c> on success.</summary>
    public SubscriptionError? Error { get; }

    /// <summary>
    /// The HTTP status of the response. <c>null</c> when none arrived. A failure can carry a 2xx: the API accepted
    /// the request, but its response could not be read.
    /// </summary>
    public HttpStatusCode? StatusCode { get; }

    /// <summary>The request URL, when known.</summary>
    public string? RequestUrl { get; }

    /// <summary>
    /// Returns the value, or throws when the call failed.
    /// </summary>
    /// <exception cref="SubscriptionException">The call failed.</exception>
    public T EnsureSuccess() => IsSuccess ? Value : throw new SubscriptionException(Error, StatusCode, RequestUrl);

    /// <summary>
    /// Creates a successful result, for example to fake <see cref="ISubscriptionClient"/> in a test.
    /// </summary>
    /// <param name="value">The returned value.</param>
    /// <param name="statusCode">The HTTP status. The client only ever reports a 2xx here.</param>
    /// <param name="requestUrl">The request URL.</param>
    public static SubscriptionResult<T> Success(T value, HttpStatusCode? statusCode = null, string? requestUrl = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new(value, null, statusCode, requestUrl);
    }

    /// <summary>
    /// Creates a failed result, for example to fake <see cref="ISubscriptionClient"/> in a test.
    /// </summary>
    /// <param name="error">Why the call failed.</param>
    /// <param name="statusCode">The HTTP status, or <c>null</c> when no response arrived.</param>
    /// <param name="requestUrl">The request URL.</param>
    public static SubscriptionResult<T> Failure(SubscriptionError error, HttpStatusCode? statusCode = null, string? requestUrl = null)
    {
        ArgumentNullException.ThrowIfNull(error);
        return new(default, error, statusCode, requestUrl);
    }
}
