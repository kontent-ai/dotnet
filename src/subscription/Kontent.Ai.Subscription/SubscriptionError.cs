using System.Text.Json.Serialization;

namespace Kontent.Ai.Subscription;

/// <summary>
/// Describes why a call failed.
/// </summary>
public sealed record SubscriptionError
{
    /// <summary>A human-readable description of the failure.</summary>
    public required string Message { get; init; }

    /// <summary>The API's identifier of the request, useful when reporting an issue. <c>null</c> when the API sent none.</summary>
    public string? RequestId { get; init; }

    /// <summary>The API's own error code, not the HTTP status. <c>null</c> when the API sent none.</summary>
    public int? ErrorCode { get; init; }

    /// <summary>The individual validation failures. Empty when there are none.</summary>
    public IReadOnlyList<ValidationError> ValidationErrors { get; init; } = [];

    /// <summary>The exception behind the failure, when there is one.</summary>
    [JsonIgnore]
    public Exception? Exception { get; init; }
}
