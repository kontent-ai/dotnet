using System.Globalization;
using Kontent.Ai.Urls.ImageTransformation;

namespace Kontent.Ai.Urls.Tests;

public class ImageUrlBuilderTests
{
    private const string BaseUrl = "https://test.com/assets/image.jpg";

    [Theory]
    [InlineData("assets/image.jpg")]
    [InlineData("file:///assets/image.jpg")]
    public void Constructor_NotAnAbsoluteHttpUrl_ThrowsArgumentException(string assetUrl)
    {
        var uri = new Uri(assetUrl, UriKind.RelativeOrAbsolute);

        var exception = Assert.Throws<ArgumentException>(() => new ImageUrlBuilder(uri));

        Assert.Equal("assetUrl", exception.ParamName);
    }

    [Fact]
    public void Constructor_HttpUrl_Transforms()
    {
        var builder = new ImageUrlBuilder(new Uri("http://test.com/assets/image.jpg")).WithWidth(100);

        Assert.Equal("http://test.com/assets/image.jpg?w=100", builder.Url.ToString());
    }

    [Theory]
    [InlineData(200, "?w=200")]
    [InlineData(97.01234567891, "?w=97.0123456789")]
    public void WithWidth_FormatsTheNumber(double width, string expectedQuery) =>
        Assert.Equal(expectedQuery, new ImageUrlBuilder(BaseUrl).WithWidth(width).Url.Query);

    [Theory]
    [InlineData("clip", "?fit=clip")]
    [InlineData("scale", "?fit=scale")]
    [InlineData("crop", "?fit=crop")]
    [InlineData(" Crop ", "?fit=crop")]
    public void WithFitMode_FitModeName_TransformedQuery(string fitMode, string expectedQuery) =>
        Assert.Equal(expectedQuery, new ImageUrlBuilder(BaseUrl).WithFitMode(fitMode).Url.Query);

    [Theory]
    [InlineData("fill")]
    [InlineData("2")]
    [InlineData("clip,scale")]
    public void WithFitMode_NotAFitModeName_LeavesTheUrlUnchanged(string fitMode) =>
        Assert.Equal(BaseUrl, new ImageUrlBuilder(BaseUrl).WithFitMode(fitMode).Url.ToString());

    [Theory]
    [InlineData("gif", "?fm=gif")]
    [InlineData("png", "?fm=png")]
    [InlineData("png8", "?fm=png8")]
    [InlineData("jpg", "?fm=jpg")]
    [InlineData("pjpg", "?fm=pjpg")]
    [InlineData("webp", "?fm=webp")]
    [InlineData(" JPG ", "?fm=jpg")]
    public void WithFormat_FormatName_TransformedQuery(string format, string expectedQuery) =>
        Assert.Equal(expectedQuery, new ImageUrlBuilder(BaseUrl).WithFormat(format).Url.Query);

    [Theory]
    [InlineData("jpeg")]
    [InlineData("png,pjpg")]
    public void WithFormat_NotAFormatName_LeavesTheUrlUnchanged(string format) =>
        Assert.Equal(BaseUrl, new ImageUrlBuilder(BaseUrl).WithFormat(format).Url.ToString());

    [Fact]
    public void WithFocalPointCrop_SetsTheFitModeToo() =>
        Assert.Equal(
            "?fit=crop&crop=focalpoint&fp-x=0.5&fp-y=0.25&fp-z=2",
            new ImageUrlBuilder(BaseUrl).WithFocalPointCrop(0.5, 0.25, 2).Url.Query);

    [Theory]
    [InlineData(ImageCompression.Lossless, "?lossless=true")]
    [InlineData(ImageCompression.Lossy, "?lossless=false")]
    public void WithCompression_TransformedQuery(ImageCompression compression, string expectedQuery) =>
        Assert.Equal(expectedQuery, new ImageUrlBuilder(BaseUrl).WithCompression(compression).Url.Query);

    [Fact]
    public void SetTransformationMultipleTimes_LastOverwrites() =>
        Assert.Equal("?w=100&h=30", new ImageUrlBuilder(BaseUrl).WithWidth(15).WithHeight(30).WithWidth(100).Url.Query);

    [Fact]
    public void ComplexTransformation_CultureWithDecimalComma_TransformedQuery()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("cs-CZ");
        try
        {
            var builder = new ImageUrlBuilder(BaseUrl)
                .WithWidth(100.5)
                .WithHeight(50.25)
                .WithFitMode(ImageFitMode.Scale)
                .WithDpr(1.5)
                .WithRectangleCrop(0.5, 0.4, 20, 30)
                .WithAutomaticFormat(ImageFormat.Jpg)
                .WithQuality(60.66)
                .WithCompression(ImageCompression.Lossless);

            Assert.Equal(
                "?w=100.5&h=50.25&fit=scale&dpr=1.5&rect=0.5,0.4,20,30&fm=jpg&auto=format&q=60.66&lossless=true",
                builder.Url.Query);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    // An asset URL that already carries a query is what a default rendition preset produces. Applying a
    // relative reference with its own query replaces the base one wholesale, so the rendition silently
    // disappeared the moment any transformation was added.
    [Fact]
    public void Url_AssetUrlWithExistingQuery_KeepsWhatTheTransformationsDoNotOverride()
    {
        var builder = new ImageUrlBuilder($"{BaseUrl}?w=800&fm=webp").WithHeight(100).WithWidth(200);

        Assert.Equal($"{BaseUrl}?w=200&fm=webp&h=100", builder.Url.ToString());
    }

    [Fact]
    public void Url_NoTransformations_LeavesTheAssetUrlAsItWas() =>
        Assert.Equal($"{BaseUrl}?w=800&fm=webp", new ImageUrlBuilder($"{BaseUrl}?w=800&fm=webp").Url.ToString());
}
