using System.ComponentModel.DataAnnotations;

namespace Kontent.Ai.Subscription;

/// <summary>
/// Configuration for <see cref="SubscriptionClient"/>.
/// </summary>
/// <remarks>
/// Only <see cref="ApiKey"/> follows a configuration reload. The other options are read once, when the client is
/// created, so switching to another subscription or endpoint takes a restart. Until then, a key that comes with such
/// a switch is ignored too. Change both in one reload: a key that changes first still goes to the old address.
/// </remarks>
public sealed class SubscriptionOptions : IValidatableObject
{
    /// <summary>
    /// Gets or sets the subscription's identifier (GUID).
    /// </summary>
    [Required]
    public string SubscriptionId { get; set; } = "";

    /// <summary>
    /// Gets or sets the Subscription API key, which is not the Management API key. It is read for every request, so a
    /// new key for the same subscription takes effect without a restart.
    /// </summary>
    [Required]
    public string ApiKey { get; set; } = "";

    /// <summary>
    /// Gets or sets the API's base address, without the version and subscription path. Defaults to
    /// <c>https://manage.kontent.ai</c>.
    /// </summary>
    // Fully qualified because Refit, a global using, defines a UrlAttribute too.
    [System.ComponentModel.DataAnnotations.Url]
    public string Endpoint { get; set; } = "https://manage.kontent.ai";

    /// <summary>
    /// Gets or sets whether failed requests that are safe to repeat are retried. Defaults to <c>true</c>.
    /// </summary>
    public bool EnableResilience { get; set; } = true;

    /// <summary>
    /// Gets or sets the time limit for one request, covering its retries and the waits between them, up to the
    /// response headers. Defaults to 5 minutes.
    /// </summary>
    /// <remarks>
    /// Reading the response body is not covered. For an overall deadline, pass a <see cref="CancellationToken"/> to
    /// the call. <see cref="System.Threading.Timeout.InfiniteTimeSpan"/> removes the limit.
    /// </remarks>
    public TimeSpan Timeout { get; set; } = TimeSpan.FromMinutes(5);

    internal Uri GetBaseAddress() => new($"{Endpoint.TrimEnd('/')}/v2/subscriptions/{SubscriptionId}");

    /// <inheritdoc />
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Guid.TryParse(SubscriptionId, out var subscriptionId) || subscriptionId == Guid.Empty)
        {
            yield return new ValidationResult(
                $"SubscriptionId must be a non-empty GUID ({SubscriptionId}).",
                [nameof(SubscriptionId)]);
        }

        if (Timeout <= TimeSpan.Zero && Timeout != System.Threading.Timeout.InfiniteTimeSpan)
        {
            yield return new ValidationResult(
                "Timeout must be positive, or Timeout.InfiniteTimeSpan for no limit.",
                [nameof(Timeout)]);
        }
    }
}
