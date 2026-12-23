using System.Text.Json.Serialization;

namespace Kontent.Ai.Delivery.SharedModels;

/// <inheritdoc cref="IError" />
internal sealed record Error : IError
{
    /// <inheritdoc/>
    // Required so that a JSON body which is not the API's envelope, a proxy's for example, fails to parse and is
    // reported with its status and raw body.
    [JsonRequired]
    [JsonPropertyName("message")]
    public string Message { get; init; } = "Unknown error";

    /// <inheritdoc/>
    [JsonPropertyName("request_id")]
    public string? RequestId { get; init; }

    /// <inheritdoc/>
    [JsonPropertyName("error_code")]
    public int? ErrorCode { get; init; }

    /// <inheritdoc/>
    [JsonPropertyName("specific_code")]
    public int? SpecificCode { get; init; }

    /// <inheritdoc/>
    /// <remarks>
    /// This property is not serialized to JSON as exceptions are not meant to be persisted.
    /// </remarks>
    [JsonIgnore]
    public Exception? Exception { get; init; }
}
