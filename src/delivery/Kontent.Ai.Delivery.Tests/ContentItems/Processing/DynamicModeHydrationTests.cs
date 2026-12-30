using Kontent.Ai.Delivery.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.ContentItems.Processing;

public sealed class DynamicModeHydrationTests
{
    [Fact]
    public async Task Item_KeepsTheRawElementEnvelope()
    {
        await using var provider = await CreateProviderAsync("items/coffee_beverages_explained", "coffee_beverages_explained.json");

        var result = await provider.GetRequiredService<IDeliveryClient>().GetItem<IDynamicElements>("coffee_beverages_explained").ExecuteAsync();

        Assert.True(result.IsSuccess, result.Error?.Message);
        AssertRawTitle("Coffee Beverages Explained", result.Value.Elements);
    }

    [Fact]
    public async Task Listing_KeepsTheRawElementEnvelope()
    {
        await using var provider = await CreateProviderAsync("items", "articles_sharing_a_linked_item.json");

        var result = await provider.GetRequiredService<IDeliveryClient>().GetItems<IDynamicElements>().ExecuteAsync();

        Assert.True(result.IsSuccess, result.Error?.Message);
        AssertRawTitle("Brewing at home", result.Value.Items[0].Elements);
    }

    [Fact]
    public async Task Feed_KeepsTheRawElementEnvelope()
    {
        await using var provider = await CreateProviderAsync("items-feed", "articles_sharing_a_linked_item.json");

        var result = await provider.GetRequiredService<IDeliveryClient>().GetItemsFeed<IDynamicElements>().ExecuteAsync();

        Assert.True(result.IsSuccess, result.Error?.Message);
        AssertRawTitle("Brewing at home", result.Value.Items[0].Elements);
    }

    private static void AssertRawTitle(string expected, IDynamicElements elements)
    {
        var envelope = elements["title"];

        Assert.Equal("text", envelope.GetProperty("type").GetString());
        Assert.Equal("Title", envelope.GetProperty("name").GetString());
        Assert.Equal(expected, envelope.GetProperty("value").GetString());
    }

    private static async Task<ServiceProvider> CreateProviderAsync(string path, string fixture)
    {
        var environmentId = Guid.NewGuid().ToString();
        var mock = new MockHttpMessageHandler();
        mock.When($"https://deliver.kontent.ai/{environmentId}/{path}").Respond(
            "application/json",
            await File.ReadAllTextAsync(Path.Combine(Environment.CurrentDirectory, "Fixtures", "DeliveryClient", fixture)));
        var services = new ServiceCollection();
        services.AddDeliveryClient(
            new DeliveryOptions { EnvironmentId = environmentId },
            d => d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mock));
        return services.BuildServiceProvider();
    }
}
