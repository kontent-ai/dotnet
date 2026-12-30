using AwesomeAssertions;
using Kontent.Ai.Delivery.Abstractions;

namespace Kontent.Ai.Delivery.Tests;

public class DeliveryOptionsExtensionsTests
{
    [Fact]
    public void Extensions_NullOptions_ThrowArgumentNullException()
    {
        DeliveryOptions options = null!;

        Assert.Equal("options", Assert.Throws<ArgumentNullException>(() => options.GetBaseUrl()).ParamName);
        Assert.Equal("options", Assert.Throws<ArgumentNullException>(() => options.GetApiKey()).ParamName);
    }

    [Theory]
    [InlineData(false, "https://production.example.com/")]
    [InlineData(true, "https://preview.example.com/")]
    public void GetBaseUrl_ReturnsTheEndpointOfTheSelectedApi(bool usePreviewApi, string expected)
    {
        var options = new DeliveryOptions
        {
            UsePreviewApi = usePreviewApi,
            ProductionEndpoint = "https://production.example.com/",
            PreviewEndpoint = "https://preview.example.com/"
        };

        options.GetBaseUrl().Should().Be(expected);
    }

    [Theory]
    [InlineData(true, false, "sec.sec.sec")]
    [InlineData(false, true, "pre.pre.pre")]
    [InlineData(false, false, null)]
    public void GetApiKey_ReturnsTheKeyOfTheSelectedApi(bool useSecureAccess, bool usePreviewApi, string? expected)
    {
        var options = new DeliveryOptions
        {
            UseSecureAccess = useSecureAccess,
            SecureAccessApiKey = "sec.sec.sec",
            UsePreviewApi = usePreviewApi,
            PreviewApiKey = "pre.pre.pre"
        };

        options.GetApiKey().Should().Be(expected);
    }
}
