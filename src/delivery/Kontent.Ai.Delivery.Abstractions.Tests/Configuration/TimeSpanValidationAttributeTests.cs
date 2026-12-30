using System.ComponentModel.DataAnnotations;

namespace Kontent.Ai.Delivery.Abstractions.Tests.Configuration;

public class TimeSpanValidationAttributeTests
{
    [Theory]
    [InlineData(1L, null)]
    [InlineData(0L, "Duration must be greater than TimeSpan.Zero.")]
    [InlineData(-1L, "Duration must be greater than TimeSpan.Zero.")]
    public void PositiveTimeSpan_RejectsZeroAndBelow(long ticks, string? expectedError)
        => Assert.Equal(expectedError, Validate(new PositiveTimeSpanAttribute(), TimeSpan.FromTicks(ticks)));

    [Theory]
    [InlineData(1L, null)]
    [InlineData(0L, null)]
    [InlineData(-1L, "Duration cannot be negative.")]
    public void NonNegativeTimeSpan_RejectsBelowZero(long ticks, string? expectedError)
        => Assert.Equal(expectedError, Validate(new NonNegativeTimeSpanAttribute(), TimeSpan.FromTicks(ticks)));

    [Theory]
    [InlineData(null, null)]
    [InlineData("not a timespan", "Duration must be a TimeSpan value.")]
    public void BothAttributes_AcceptNullAndRejectOtherTypes(object? value, string? expectedError)
    {
        Assert.Equal(expectedError, Validate(new PositiveTimeSpanAttribute(), value));
        Assert.Equal(expectedError, Validate(new NonNegativeTimeSpanAttribute(), value));
    }

    [Fact]
    public void CacheOptions_RejectEveryInvalidDurationWithItsOwnMessage()
    {
        var options = new DeliveryCacheOptions
        {
            DefaultExpiration = TimeSpan.Zero,
            FailSafeMaxDuration = TimeSpan.Zero,
            FailSafeThrottleDuration = TimeSpan.FromTicks(-1),
            JitterMaxDuration = TimeSpan.FromTicks(-1)
        };
        var results = new List<ValidationResult>();

        Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);

        Assert.Equal(
            [
                "Cache default expiration must be greater than TimeSpan.Zero.",
                "Fail-safe max duration must be greater than TimeSpan.Zero.",
                "Fail-safe throttle duration cannot be negative.",
                "Jitter max duration cannot be negative."
            ],
            results.Select(r => r.ErrorMessage!).Order(StringComparer.Ordinal));
    }

    private static string? Validate(ValidationAttribute attribute, object? value)
        => attribute.GetValidationResult(value, new ValidationContext(new object()) { DisplayName = "Duration" })?.ErrorMessage;
}
