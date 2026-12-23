using System.Net;

namespace Kontent.Ai.Subscription;

/// <summary>
/// Thrown by <c>EnsureSuccess()</c> on a failed result.
/// </summary>
public sealed class SubscriptionException : Exception
{
    internal SubscriptionException(SubscriptionError error, HttpStatusCode? statusCode, string? requestUrl)
        : base($"Subscription API request failed ({statusCode?.ToString() ?? "no response"}): {error.Message}", error.Exception)
    {
        Error = error;
        StatusCode = statusCode;
        RequestUrl = requestUrl;
    }

    /// <summary>Why the call failed.</summary>
    public SubscriptionError Error { get; }

    /// <summary>The HTTP status of the response. <c>null</c> when none arrived.</summary>
    public HttpStatusCode? StatusCode { get; }

    /// <summary>The request URL, when known.</summary>
    public string? RequestUrl { get; }
}
