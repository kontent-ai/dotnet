using System.Net;
using AwesomeAssertions;
using Kontent.Ai.Common;
using Kontent.Ai.Management;
using Kontent.Ai.Management.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Subscription.Tests;

public sealed class ServiceCollectionExtensionsTests : IDisposable
{
    private const string DefaultHttpClient = "Kontent.Ai.Subscription.HttpClient.Default";

    private readonly MockHttpMessageHandler _http = new();
    private readonly ServiceCollection _services = new();

    public void Dispose() => _http.Dispose();

    [Fact]
    public void DefaultClient_ResolvesUnkeyedKeyedAndThroughTheFactory()
    {
        _services.AddSubscriptionClient(TestClient.Options());
        using var provider = _services.BuildServiceProvider();

        var client = provider.GetRequiredService<ISubscriptionClient>();

        provider.GetRequiredKeyedService<ISubscriptionClient>(NamedClients.Default).Should().BeSameAs(client);
        provider.GetRequiredService<ISubscriptionClientFactory>().Get().Should().BeSameAs(client);
    }

    [Fact]
    public void Factory_UnknownName_NamesTheMissingRegistration()
    {
        _services.AddSubscriptionClient(TestClient.Options());
        using var provider = _services.BuildServiceProvider();

        var act = () => provider.GetRequiredService<ISubscriptionClientFactory>().Get("missing");

        act.Should().Throw<InvalidOperationException>().WithMessage("*subscription client*'missing'*AddSubscriptionClient*");
    }

    [Fact]
    public void AddSubscriptionClient_RejectsNull()
    {
        FluentActions.Invoking(() => _services.AddSubscriptionClient((Action<ISubscriptionClientBuilder>)null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => _services.AddSubscriptionClient((SubscriptionOptions)null!)).Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData("", TestClient.ApiKey, "https://manage.kontent.ai", 1, "*SubscriptionId*")]
    [InlineData("not-a-guid", TestClient.ApiKey, "https://manage.kontent.ai", 1, "*SubscriptionId*not-a-guid*")]
    [InlineData("00000000-0000-0000-0000-000000000000", TestClient.ApiKey, "https://manage.kontent.ai", 1, "*SubscriptionId*")]
    [InlineData(TestClient.SubscriptionId, " ", "https://manage.kontent.ai", 1, "*ApiKey*")]
    [InlineData(TestClient.SubscriptionId, TestClient.ApiKey, "manage.kontent.ai", 1, "*Endpoint*")]
    [InlineData(TestClient.SubscriptionId, TestClient.ApiKey, "https://manage.kontent.ai", 0, "*Timeout*")]
    public void InvalidOptions_FailNamingTheOption(string subscriptionId, string apiKey, string endpoint, int timeoutSeconds, string message)
    {
        _services.AddSubscriptionClient(new SubscriptionOptions
        {
            SubscriptionId = subscriptionId,
            ApiKey = apiKey,
            Endpoint = endpoint,
            Timeout = TimeSpan.FromSeconds(timeoutSeconds),
        });
        using var provider = _services.BuildServiceProvider();

        var act = () => provider.GetRequiredService<ISubscriptionClient>();

        act.Should().Throw<OptionsValidationException>().WithMessage(message);
    }

    [Fact]
    public void Timeout_DefaultsToFiveMinutesAndCanBeRemoved()
    {
        _services.AddSubscriptionClient(TestClient.Options());
        _services.AddSubscriptionClient("unlimited", subscription => subscription.Options.Configure(o =>
        {
            Configure(o, TestClient.ApiKey);
            o.Timeout = Timeout.InfiniteTimeSpan;
        }));
        using var provider = _services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IHttpClientFactory>();

        factory.CreateClient(DefaultHttpClient).Timeout.Should().Be(TimeSpan.FromMinutes(5));
        factory.CreateClient("Kontent.Ai.Subscription.HttpClient.unlimited").Timeout.Should().Be(Timeout.InfiniteTimeSpan);
    }

    [Fact]
    public async Task BindConfiguration_ReachesTheUrlAndTheKey()
    {
        _services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Subscription:SubscriptionId"] = TestClient.SubscriptionId,
                ["Subscription:ApiKey"] = "configured-key",
                ["Subscription:Endpoint"] = "https://example.test/",
            })
            .Build());
        _services.AddSubscriptionClient(subscription =>
        {
            subscription.Options.BindConfiguration("Subscription");
            TestClient.UseHandler(subscription, _http);
        });
        _http.Expect($"https://example.test/v2/subscriptions/{TestClient.SubscriptionId}/datacenters")
            .WithHeaders("Authorization", "Bearer configured-key")
            .RespondJson(HttpStatusCode.OK, "[]");
        using var provider = _services.BuildServiceProvider();

        (await provider.GetRequiredService<ISubscriptionClient>().ListDatacentersAsync()).IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData("Subscription:Endpoint", "https://example.test")]
    [InlineData("Subscription:SubscriptionId", "7d1b2f0e-5a43-4c57-9d0e-3f1c8a6b2e94")]
    public async Task Reload_TakesANewKey_UnlessItComesWithAnotherEndpointOrSubscription(string setting, string value)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Subscription:SubscriptionId"] = TestClient.SubscriptionId,
                ["Subscription:ApiKey"] = "old-key",
            })
            .Build();
        _services.AddSingleton<IConfiguration>(configuration);
        _services.AddSubscriptionClient(subscription =>
        {
            subscription.Options.BindConfiguration("Subscription");
            TestClient.UseHandler(subscription, _http);
        });
        var keys = RecordKeys(_http);
        using var provider = _services.BuildServiceProvider();
        var client = provider.GetRequiredService<ISubscriptionClient>();

        await client.ListDatacentersAsync();
        configuration["Subscription:ApiKey"] = "new-key";
        configuration.Reload();
        await client.ListDatacentersAsync();
        configuration["Subscription:ApiKey"] = "key-for-elsewhere";
        configuration[setting] = value;
        configuration.Reload();
        await client.ListDatacentersAsync();

        keys.Should().Equal("old-key", "new-key", "new-key");
    }

    // IHttpClientFactory pools handlers, so the client can get one that was built before the reload.
    [Fact]
    public async Task Reload_BeforeTheClientIsCreated_AppliesTheNewKeyToTheNewEndpoint()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Subscription:SubscriptionId"] = TestClient.SubscriptionId,
                ["Subscription:ApiKey"] = "old-key",
                ["Subscription:Endpoint"] = "https://example.test",
            })
            .Build();
        _services.AddSingleton<IConfiguration>(configuration);
        _services.AddSubscriptionClient(subscription =>
        {
            subscription.Options.BindConfiguration("Subscription");
            TestClient.UseHandler(subscription, _http);
        });
        var keys = RecordKeys(_http);
        using var provider = _services.BuildServiceProvider();
        using var pooled = provider.GetRequiredService<IHttpClientFactory>().CreateClient(DefaultHttpClient);

        configuration["Subscription:ApiKey"] = "new-key";
        configuration["Subscription:Endpoint"] = "https://manage.kontent.ai";
        configuration.Reload();
        await provider.GetRequiredService<ISubscriptionClient>().ListDatacentersAsync();

        keys.Should().Equal("new-key");
    }

    [Fact]
    public async Task OptionsInstance_IsCopied()
    {
        var options = TestClient.Options();
        _services.AddSubscriptionClient(options, subscription => TestClient.UseHandler(subscription, _http));
        var keys = RecordKeys(_http);
        using var provider = _services.BuildServiceProvider();
        var client = provider.GetRequiredService<ISubscriptionClient>();

        options.ApiKey = "changed-later";
        await client.ListDatacentersAsync();

        keys.Should().Equal(TestClient.ApiKey);
    }

    [Fact]
    public async Task DefaultResilience_RetriesAndSendsEachHeaderOnce()
    {
        var requests = new List<(int Keys, int SdkIds, string SdkId)>();
        _http.When("*").Respond(request =>
        {
            var sdkIds = request.Headers.GetValues("X-KC-SDKID").ToArray();
            requests.Add((request.Headers.GetValues("Authorization").Count(), sdkIds.Length, sdkIds[0]));
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        });
        using var client = TestClient.Create(_http);

        (await client.ListDatacentersAsync()).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        requests.Should().HaveCount(4).And.AllSatisfy(request =>
        {
            request.Keys.Should().Be(1);
            request.SdkIds.Should().Be(1);
            request.SdkId.Should().StartWith("nuget.org;Kontent.Ai.Subscription;");
        });
    }

    [Fact]
    public async Task DisabledOrReplacedResilience_DoesNotRetry()
    {
        var failing = _http.When("*").Respond(HttpStatusCode.ServiceUnavailable);
        using var disabled = TestClient.Create(_http, subscription => subscription.Options.Configure(o => o.EnableResilience = false));
        using var replaced = TestClient.Create(_http, subscription => subscription.ConfigureResilience(_ => { }).Should().BeSameAs(subscription));

        await disabled.ListDatacentersAsync();
        await replaced.ListDatacentersAsync();

        _http.GetMatchCount(failing).Should().Be(2);
    }

    [Fact]
    public void PrimaryHandler_RecyclesConnections()
    {
        _services.AddSubscriptionClient(TestClient.Options());

        PrimaryHandler().Should().BeOfType<SocketsHttpHandler>()
            .Which.PooledConnectionLifetime.Should().Be(TimeSpan.FromMinutes(2));
    }

    [Fact]
    public void ConsumersHttpClientConfiguration_RunsLast()
    {
        _services.AddSubscriptionClient(TestClient.Options(), subscription => TestClient.UseHandler(subscription, _http));

        PrimaryHandler().Should().BeSameAs(_http);
    }

    [Fact]
    public async Task ManagementClientWithTheSameName_KeepsItsOwnSettings()
    {
        const string otherSubscription = "11111111-1111-1111-1111-111111111111";
        using var managementHttp = new MockHttpMessageHandler();
        var managementRequest = managementHttp.When($"https://manage.kontent.ai/v2/subscriptions/{otherSubscription}/projects")
            .WithHeaders("Authorization", "Bearer management-key")
            .RespondJson(HttpStatusCode.OK, """{"projects":[],"pagination":{}}""");
        var subscriptionRequest = _http.When(TestClient.DatacentersUrl)
            .WithHeaders("Authorization", $"Bearer {TestClient.ApiKey}")
            .RespondJson(HttpStatusCode.OK, "[]");
        _services.AddManagementClient("eu", management =>
        {
            management.Options.Configure(o =>
            {
                o.SubscriptionId = otherSubscription;
                o.ApiKey = "management-key";
            });
            management.SubscriptionHttpClient.ConfigurePrimaryHttpMessageHandler(() => managementHttp);
        });
        _services.AddSubscriptionClient("eu", subscription =>
        {
            subscription.Options.Configure(o => Configure(o, TestClient.ApiKey));
            TestClient.UseHandler(subscription, _http);
        });
        using var provider = _services.BuildServiceProvider();

        await provider.GetRequiredKeyedService<IManagementClient>("eu").ListSubscriptionProjectsAsync();
        await provider.GetRequiredKeyedService<ISubscriptionClient>("eu").ListDatacentersAsync();

        managementHttp.GetMatchCount(managementRequest).Should().Be(1);
        _http.GetMatchCount(subscriptionRequest).Should().Be(1);
    }

    private static void Configure(SubscriptionOptions options, string apiKey)
    {
        options.SubscriptionId = TestClient.SubscriptionId;
        options.ApiKey = apiKey;
    }

    private static List<string?> RecordKeys(MockHttpMessageHandler http)
    {
        var keys = new List<string?>();
        http.When(TestClient.DatacentersUrl).Respond(request =>
        {
            keys.Add(request.Headers.Authorization?.Parameter);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]") };
        });
        return keys;
    }

    private HttpMessageHandler PrimaryHandler()
    {
        using var provider = _services.BuildServiceProvider();
        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(DefaultHttpClient);
        while (handler is DelegatingHandler { InnerHandler: { } inner })
        {
            handler = inner;
        }

        return handler;
    }
}
