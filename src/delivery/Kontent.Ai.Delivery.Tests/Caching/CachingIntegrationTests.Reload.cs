using Kontent.Ai.Delivery.Abstractions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.Caching;

public partial class CachingIntegrationTests
{
    [Fact]
    public async Task QueryCreatedBeforePreviewReload_DoesNotPopulateProductionCache()
    {
        var mock = new MockHttpMessageHandler();
        var types = await ReadFixtureAsync("DeliveryClient/types_accessory.json");
        mock.Expect($"{PreviewBaseUrl}/types").Respond("application/json", types);
        mock.Expect($"{BaseUrl}/types").Respond("application/json", types);
        var configuration = CreateConfiguration();
        using var provider = BuildReloadableProvider(configuration, mock);
        var client = provider.GetRequiredService<IDeliveryClient>();
        var query = client.GetTypes();

        configuration["UsePreviewApi"] = "true";
        configuration.Reload();
        Assert.True((await query.ExecuteAsync()).IsSuccess);

        configuration["UsePreviewApi"] = "false";
        configuration.Reload();
        Assert.False((await client.GetTypes().ExecuteAsync()).IsCacheHit);
        Assert.True((await query.ExecuteAsync()).IsCacheHit);
        mock.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task EnvironmentReload_BypassesOriginalCacheUntilEnvironmentReturns()
    {
        var other = Guid.NewGuid();
        var mock = new MockHttpMessageHandler();
        var types = await ReadFixtureAsync("DeliveryClient/types_accessory.json");
        mock.Expect($"{BaseUrl}/types").Respond("application/json", types);
        mock.Expect($"https://deliver.kontent.ai/{other}/types").Respond("application/json", types);
        mock.Expect($"https://deliver.kontent.ai/{other}/types*").Respond("application/json", types);
        mock.Expect($"{BaseUrl}/types*").Respond("application/json", types);
        var configuration = CreateConfiguration();
        using var provider = BuildReloadableProvider(configuration, mock);
        var client = provider.GetRequiredService<IDeliveryClient>();
        Assert.True((await client.GetTypes().ExecuteAsync()).IsSuccess);

        configuration["EnvironmentId"] = other.ToString();
        configuration.Reload();
        Assert.False((await client.GetTypes().ExecuteAsync()).IsCacheHit);
        Assert.True((await client.GetTypes().Skip(1).ExecuteAsync()).IsSuccess);

        configuration["EnvironmentId"] = _guid.ToString();
        configuration.Reload();
        Assert.True((await client.GetTypes().ExecuteAsync()).IsCacheHit);
        Assert.False((await client.GetTypes().Skip(1).ExecuteAsync()).IsCacheHit);
        mock.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task CacheFill_ReloadBetweenAttempts_KeepsOriginalEndpoint()
    {
        var configuration = CreateConfiguration();
        var mock = new MockHttpMessageHandler();
        var types = await ReadFixtureAsync("DeliveryClient/types_accessory.json");
        mock.Expect($"{BaseUrl}/types").Respond(_ =>
        {
            configuration["UsePreviewApi"] = "true";
            configuration.Reload();
            return new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable);
        });
        mock.Expect($"{BaseUrl}/types").Respond("application/json", types);
        mock.Expect($"{PreviewBaseUrl}/types").Respond("application/json", types);
        using var provider = BuildReloadableProvider(configuration, mock);
        var client = provider.GetRequiredService<IDeliveryClient>();

        Assert.True((await client.GetTypes().ExecuteAsync()).IsSuccess);
        Assert.True((await client.GetTypes().ExecuteAsync()).IsSuccess);
        mock.VerifyNoOutstandingExpectation();
    }

    private IConfigurationRoot CreateConfiguration()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
        configuration["EnvironmentId"] = _guid.ToString();
        configuration["PreviewApiKey"] = "preview.api.key";
        return configuration;
    }

    private static ServiceProvider BuildReloadableProvider(IConfiguration configuration, MockHttpMessageHandler mock)
    {
        var services = new ServiceCollection();
        services.AddDeliveryClient(d =>
        {
            d.Options.Bind(configuration);
            d.UseMemoryCache();
            d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mock);
            d.TuneRetry(retry => retry.Delay = TimeSpan.FromMilliseconds(1));
        });
        return services.BuildServiceProvider();
    }
}
