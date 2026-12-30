using System.ComponentModel.DataAnnotations;

namespace Kontent.Ai.Delivery.Abstractions.Tests.Configuration;

public class DeliveryOptionsValidatorTests
{
    private const string EnvironmentId = "550cec62-90a6-4ab3-b3e4-3d0bb4c04f5c";
    private const string ApiKey = "abc.def.ghi";
    private const string MutualExclusionError = "Cannot use both Preview API and Secure Access simultaneously.";

    [Fact]
    public void ValidOptions_Pass()
    {
        var options = new DeliveryOptions
        {
            EnvironmentId = EnvironmentId,
            UsePreviewApi = true,
            PreviewApiKey = ApiKey,
            CustomAssetDomain = "https://assets.example.com",
            Timeout = Timeout.InfiniteTimeSpan
        };

        Assert.Empty(Validate(options));
    }

    [Theory]
    [InlineData(null, "The EnvironmentId field is required.")]
    [InlineData("", "The EnvironmentId field is required.")]
    [InlineData("123-456", "The environment ID must be a valid GUID.")]
    [InlineData("00000000-0000-0000-0000-000000000000", "EnvironmentId cannot be an empty GUID.")]
    public void InvalidEnvironmentId_Fails(string? environmentId, string expectedError)
    {
        var result = Assert.Single(Validate(new DeliveryOptions { EnvironmentId = environmentId! }));

        Assert.Equal(expectedError, result.ErrorMessage);
        Assert.Equal([nameof(DeliveryOptions.EnvironmentId)], result.MemberNames);
    }

    [Fact]
    public void PreviewAndSecureAccessTogether_Fail()
    {
        var options = new DeliveryOptions
        {
            EnvironmentId = EnvironmentId,
            UsePreviewApi = true,
            PreviewApiKey = ApiKey,
            UseSecureAccess = true,
            SecureAccessApiKey = ApiKey
        };

        var result = Assert.Single(Validate(options));

        Assert.Equal(MutualExclusionError, result.ErrorMessage);
        Assert.Equal([nameof(DeliveryOptions.UsePreviewApi), nameof(DeliveryOptions.UseSecureAccess)], result.MemberNames);
    }

    // Called directly: through the validator, the attribute errors come first and Validate never runs.
    [Theory]
    [InlineData("   ", new[] { MutualExclusionError })]
    [InlineData("not-a-guid", new[] { MutualExclusionError, "The environment ID must be a valid GUID." })]
    public void Validate_ReportsEveryError_AndLeavesABlankEnvironmentIdToRequired(string environmentId, string[] expectedErrors)
    {
        var options = new DeliveryOptions { EnvironmentId = environmentId, UsePreviewApi = true, UseSecureAccess = true };

        var results = options.Validate(new ValidationContext(options));

        Assert.Equal(expectedErrors, results.Select(r => r.ErrorMessage));
    }

    [Theory]
    [InlineData(null, "PreviewApiKey is required when using the Preview API.")]
    [InlineData("   ", "PreviewApiKey is required when using the Preview API.")]
    [InlineData("badPreviewApiFormat", "The Preview API key must be a valid API key.")]
    public void PreviewWithInvalidKey_Fails(string? key, string expectedError)
    {
        var options = new DeliveryOptions { EnvironmentId = EnvironmentId, UsePreviewApi = true, PreviewApiKey = key };

        Assert.Contains(Validate(options), r => r.ErrorMessage == expectedError);
    }

    [Theory]
    [InlineData(null, "SecureAccessApiKey is required when using the Production API with secure access.")]
    [InlineData("   ", "SecureAccessApiKey is required when using the Production API with secure access.")]
    [InlineData("invalid", "The Secure Access API key must be a valid API key.")]
    public void SecureAccessWithInvalidKey_Fails(string? key, string expectedError)
    {
        var options = new DeliveryOptions { EnvironmentId = EnvironmentId, UseSecureAccess = true, SecureAccessApiKey = key };

        Assert.Contains(Validate(options), r => r.ErrorMessage == expectedError);
    }

    [Fact]
    public void InvalidEndpoints_Fail()
    {
        var options = new DeliveryOptions
        {
            EnvironmentId = EnvironmentId,
            ProductionEndpoint = "invalid",
            PreviewEndpoint = "invalid"
        };

        Assert.Equal(
            [nameof(DeliveryOptions.PreviewEndpoint), nameof(DeliveryOptions.ProductionEndpoint)],
            Validate(options).SelectMany(r => r.MemberNames).Order());
    }

    [Theory]
    [InlineData("not a valid uri", "not a valid fully-qualified http, https, or ftp URL")]
    [InlineData("https://", "is not a valid absolute URI")]
    [InlineData("https://cdn.example.com/assets", "must be a root domain without a path")]
    [InlineData("https://assets.example.com?version=2", "must not contain a query string")]
    [InlineData("https://assets.example.com#section", "must not contain a fragment")]
    public void InvalidCustomAssetDomain_Fails(string domain, string expectedError)
    {
        var options = new DeliveryOptions { EnvironmentId = EnvironmentId, CustomAssetDomain = domain };

        var result = Assert.Single(Validate(options));

        Assert.Contains(expectedError, result.ErrorMessage);
        Assert.Equal([nameof(DeliveryOptions.CustomAssetDomain)], result.MemberNames);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void NonPositiveTimeout_Fails(int seconds)
    {
        var options = new DeliveryOptions { EnvironmentId = EnvironmentId, Timeout = TimeSpan.FromSeconds(seconds) };

        var result = Assert.Single(Validate(options));

        Assert.Equal([nameof(DeliveryOptions.Timeout)], result.MemberNames);
    }

    private static List<ValidationResult> Validate(DeliveryOptions options)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);
        return results;
    }
}
