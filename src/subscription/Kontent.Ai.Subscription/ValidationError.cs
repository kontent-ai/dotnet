namespace Kontent.Ai.Subscription;

/// <summary>
/// One validation failure within a <see cref="SubscriptionError"/>.
/// </summary>
public sealed record ValidationError
{
    /// <summary>A human-readable description of the failure.</summary>
    public string Message { get; init; } = "";

    /// <summary>The path into the request body the failure refers to, when the API sends one.</summary>
    public string? Path { get; init; }

    /// <summary>The line in the request body the failure refers to, when the API sends one.</summary>
    public int? Line { get; init; }

    /// <summary>The position on that line, when the API sends one.</summary>
    public int? Position { get; init; }
}
