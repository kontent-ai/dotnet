// Shared source, compiled into each SDK assembly - see src/common/README.md.

// Refit resolves through each consuming project's global usings; see src/common/README.md.

using System.Net;

namespace Kontent.Ai.Common.Http;

/// <summary>
/// Reading a Refit response the same way in every SDK. The mapping onto each product's result type
/// stays with that product - only the parts that touch no product type live here.
/// </summary>
internal static class RefitResponses
{
    private const int MaxRawBodyLength = 500;

    /// <summary>
    /// Resolves the HTTP status of a Refit response.
    /// </summary>
    /// <remarks>
    /// Null when no response was received at all - a transport-level failure. <c>default</c> rather than
    /// an invented code, because no HTTP exchange completed.
    /// </remarks>
    internal static HttpStatusCode StatusOf(IApiResponse response) => response.StatusCode ?? default;

    internal static string? RequestUrl(IApiResponse response) => response.RequestMessage?.RequestUri?.ToString();

    /// <summary>
    /// Caps a raw response body before it goes into an error message. Reached when the body was not the
    /// API's error envelope - an HTML 5xx page or plain text - which can be arbitrarily long.
    /// </summary>
    internal static string TruncateBody(string body) =>
        body.Length > MaxRawBodyLength ? body[..MaxRawBodyLength] + "... (truncated)" : body;
}
