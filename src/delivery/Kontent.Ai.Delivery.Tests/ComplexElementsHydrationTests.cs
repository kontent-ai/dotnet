using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Tests.Models.ContentTypes;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests;

/// <summary>
/// Taxonomy, date and time, asset and rich text elements of recorded responses, read through a strongly typed model.
/// </summary>
public class ComplexElementsHydrationTests
{
    [Fact]
    public async Task ItemWithSeveralTermsAndNoRenditions_IsHydrated()
    {
        var article = await GetArticleAsync("ContentLinkResolver", "coffee_processing_techniques");

        Assert.Equal("Coffee processing techniques", article.Title);
        Assert.Equal(
            [("Coffee blogger", "coffee_blogger"), ("Coffee lover", "coffee_lover")],
            article.Personas!.Select(term => (term.Name, term.Codename)));
        Assert.Equal(new DateTime(2014, 11, 2, 0, 0, 0, DateTimeKind.Utc), article.PostDate!.Value);
        Assert.Equal(2, article.BodyCopy.GetContentItemLinks().Count());

        var asset = Assert.Single(article.TeaserImage!);
        Assert.Equal("coffee-processing-techniques-1080px.jpg", asset.Name);
        Assert.Equal("image/jpeg", asset.Type);
        Assert.Equal(108409, asset.Size);
        Assert.Equal("Dry process (also known as unwashed or natural coffee)", asset.Description);
        Assert.EndsWith("/coffee-processing-techniques-1080px.jpg", asset.Url, StringComparison.Ordinal);
        Assert.Null(asset.Width);
        Assert.Null(asset.Height);
        Assert.Empty(asset.Renditions);
    }

    [Fact]
    public async Task ItemWithTimezoneAndRenditions_IsHydrated()
    {
        var article = await GetArticleAsync("DeliveryClient", "coffee_beverages_explained");

        Assert.Equal("Coffee Beverages Explained", article.Title);
        var term = Assert.Single(article.Personas!);
        Assert.Equal(("Coffee lover", "coffee_lover"), (term.Name, term.Codename));
        Assert.Equal(new DateTime(2014, 11, 18, 0, 0, 0, DateTimeKind.Utc), article.PostDate!.Value);
        Assert.Equal(DateTimeKind.Utc, article.PostDate.Value!.Value.Kind);
        Assert.Equal("Europe/Prague", article.PostDate.DisplayTimezone);

        var asset = Assert.Single(article.TeaserImage!);
        Assert.Equal("coffee-beverages-explained-1080px.jpg", asset.Name);
        Assert.Equal("image/jpeg", asset.Type);
        Assert.Equal(90895, asset.Size);
        Assert.Equal("Professional Espresso Machine", asset.Description);
        Assert.EndsWith("/coffee-beverages-explained-1080px.jpg", asset.Url, StringComparison.Ordinal);
        Assert.Equal(800, asset.Width);
        Assert.Equal(600, asset.Height);

        var (preset, rendition) = Assert.Single(asset.Renditions);
        Assert.Equal("default", preset);
        Assert.Equal(200, rendition.Width);
        Assert.Equal(150, rendition.Height);
        Assert.Equal("w=200&h=150&fit=clip&rect=7,23,300,200", rendition.Query);
    }

    private static async Task<Article> GetArticleAsync(string fixtureFolder, string codename)
    {
        var environmentId = Guid.NewGuid().ToString();
        var mock = new MockHttpMessageHandler();
        mock.When($"https://deliver.kontent.ai/{environmentId}/items/{codename}").Respond(
            "application/json",
            await File.ReadAllTextAsync(Path.Combine(Environment.CurrentDirectory, "Fixtures", fixtureFolder, $"{codename}.json")));
        var services = new ServiceCollection();
        services.AddDeliveryClient(
            new DeliveryOptions { EnvironmentId = environmentId },
            d => d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mock));
        await using var provider = services.BuildServiceProvider();

        var result = await provider.GetRequiredService<IDeliveryClient>().GetItem<Article>(codename).ExecuteAsync();

        Assert.True(result.IsSuccess, result.Error?.Message);
        return result.Value.Elements;
    }
}
