using Kontent.Ai.Delivery.ContentItems.Mapping;

namespace Kontent.Ai.Delivery.Tests.ContentItems.Mapping;

public sealed class AssetUrlRewriterTests
{
    private const string AssetUrl = "https://assets-eu-01.kc-usercontent.com/env-id/asset-id/file.jpg";

    [Theory]
    [InlineData(AssetUrl, "https://assets.example.com", "https://assets.example.com/env-id/asset-id/file.jpg")]
    [InlineData(AssetUrl + "?w=200&h=100", "https://assets.example.com", "https://assets.example.com/env-id/asset-id/file.jpg?w=200&h=100")]
    [InlineData(AssetUrl, "http://assets.example.com", "http://assets.example.com/env-id/asset-id/file.jpg")]
    [InlineData(AssetUrl, "https://assets.example.com:8443", "https://assets.example.com:8443/env-id/asset-id/file.jpg")]
    public void RewriteUrl_ReplacesSchemeHostAndPort(string url, string customDomain, string expected) =>
        Assert.Equal(expected, AssetUrlRewriter.RewriteUrl(url, new Uri(customDomain)));

    [Theory]
    [InlineData(AssetUrl, null)]
    [InlineData("", "https://assets.example.com")]
    [InlineData("not-a-valid-url", "https://assets.example.com")]
    public void RewriteUrl_NothingToRewrite_ReturnsTheOriginal(string url, string? customDomain) =>
        Assert.Equal(url, AssetUrlRewriter.RewriteUrl(url, customDomain is null ? null : new Uri(customDomain)));
}
