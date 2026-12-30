using Kontent.Ai.Delivery.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.Filtering;

public class EnumerateItemsLanguageFallbackTests
{
    private readonly string _env = Guid.NewGuid().ToString();
    private readonly MockHttpMessageHandler _mockHttp = new();

    [Theory]
    [InlineData(LanguageFallbackMode.Disabled, "language=es-ES&system.language[eq]=es-ES")]
    [InlineData(LanguageFallbackMode.Enabled, "language=es-ES")]
    public async Task ItemsFeed_WithLanguageCalledTwice_LastCallWins(LanguageFallbackMode secondMode, string expectedQuery)
    {
        ExpectFeed().WithExactQueryString(expectedQuery).Respond("application/json", EmptyFeed);

        var result = await CreateClient().GetItemsFeed()
            .WithLanguage("en-US", LanguageFallbackMode.Disabled)
            .WithLanguage("es-ES", secondMode)
            .ExecuteAsync();

        Assert.True(result.IsSuccess);
        _mockHttp.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task ItemsFeed_ChainedParameters_AreForwarded()
    {
        ExpectFeed()
            .WithExactQueryString("language=es-ES&elements=title&order=system.name[desc]&elements.title[eq]=Coffee")
            .With(req => !req.Headers.Contains("X-KC-Wait-For-Loading-New-Content"))
            .Respond("application/json", EmptyFeed);

        var result = await CreateClient().GetItemsFeed()
            .WithLanguage("es-ES")
            .WithElements("title")
            .OrderBy("system.name", OrderingMode.Descending)
            .WaitForLoadingNewContent()
            .WaitForLoadingNewContent(false)
            .Where(f => f.Element("title").IsEqualTo("Coffee"))
            .ExecuteAsync();

        Assert.True(result.IsSuccess);
        _mockHttp.VerifyNoOutstandingExpectation();
    }

    private const string EmptyFeed = """{"items":[],"modular_content":{}}""";

    private MockedRequest ExpectFeed() => _mockHttp.Expect($"https://deliver.kontent.ai/{_env}/items-feed");

    private IDeliveryClient CreateClient()
    {
        var services = new ServiceCollection();
        services.AddDeliveryClient(new DeliveryOptions { EnvironmentId = _env }, d => d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => _mockHttp));
        return services.BuildServiceProvider().GetRequiredService<IDeliveryClient>();
    }
}
