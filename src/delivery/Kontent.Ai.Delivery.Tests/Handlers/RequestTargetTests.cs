using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Api;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Refit;

namespace Kontent.Ai.Delivery.Tests.Handlers;

/// <summary>
/// Where each request goes and which key it carries, seen from below the SDK's handlers.
/// </summary>
public class RequestTargetTests
{
    private const string EnvironmentId = "11111111-2222-3333-4444-555555555555";
    private const string OtherEnvironmentId = "66666666-7777-8888-9999-000000000000";
    private const string SecureKey = "secure.access.key";
    private const string PreviewKey = "preview.api.key";
    private const string DefaultProduction = "https://deliver.kontent.ai";
    private const string DefaultPreview = "https://preview-deliver.kontent.ai";
    private const string CustomA = "https://custom-a.example.com";
    private const string CustomB = "https://custom-b.example.com";

    [Theory]
    [InlineData(CustomA, CustomB)]
    [InlineData(CustomA, DefaultProduction)]
    [InlineData(CustomA + "/proxy", CustomB)]
    [InlineData(DefaultProduction, CustomB)]
    [InlineData(CustomB, CustomB)]
    public async Task EndpointReload_NextRequestGoesToTheNewEndpoint(string before, string after)
    {
        var configuration = CreateConfiguration(("UseSecureAccess", "true"), ("ProductionEndpoint", before));
        var recorder = new Recorder();
        await using var provider = BuildProvider(configuration, recorder);
        var client = provider.GetRequiredService<IDeliveryClient>();
        await client.GetItems().Depth(1).ExecuteAsync();

        Reload(configuration, ("ProductionEndpoint", after));
        await client.GetItems().Depth(1).ExecuteAsync();

        Assert.Equal(($"{after}/{EnvironmentId}/items?depth=1", $"Bearer {SecureKey}"), recorder.Sent[^1]);
    }

    [Theory]
    [InlineData(CustomA, CustomB)]
    [InlineData(DefaultProduction, DefaultPreview)]
    public async Task PreviewSwitch_NextRequestGoesToThePreviewEndpoint(string production, string preview)
    {
        var configuration = CreateConfiguration(("ProductionEndpoint", production), ("PreviewEndpoint", preview));
        var recorder = new Recorder();
        await using var provider = BuildProvider(configuration, recorder);
        var client = provider.GetRequiredService<IDeliveryClient>();
        await client.GetItems().Depth(1).ExecuteAsync();

        Reload(configuration, ("UsePreviewApi", "true"));
        await client.GetItems().Depth(1).ExecuteAsync();

        Assert.Equal(
            [($"{production}/{EnvironmentId}/items?depth=1", null), ($"{preview}/{EnvironmentId}/items?depth=1", $"Bearer {PreviewKey}")],
            recorder.Sent);
    }

    [Theory]
    [InlineData(CustomA + "/", $"{CustomA}/{EnvironmentId}/items")]
    [InlineData(CustomA + ":8443", $"{CustomA}:8443/{EnvironmentId}/items")]
    [InlineData(CustomA + "/proxy/v1", $"{CustomA}/{EnvironmentId}/proxy/v1/items")]
    [InlineData(CustomA + "/proxy/v1/", $"{CustomA}/{EnvironmentId}/proxy/v1/items")]
    [InlineData($"{CustomA}/{EnvironmentId}", $"{CustomA}/{EnvironmentId}/items")]
    public async Task EndpointWithAPath_KeepsItAfterTheEnvironmentId(string endpoint, string expected)
    {
        var recorder = new Recorder();
        await using var provider = BuildProvider(CreateConfiguration(("ProductionEndpoint", endpoint)), recorder);

        await provider.GetRequiredService<IDeliveryClient>().GetItems().ExecuteAsync();

        Assert.Equal([(expected, null)], recorder.Sent);
    }

    /// <summary>
    /// Without Refit's marker the handler sends a request with no key, so an upgrade that stops setting it must
    /// fail here, for every method of the contract and on the retry too.
    /// </summary>
    [Fact]
    public async Task EveryEndpoint_CarriesTheKeyOnEveryAttempt()
    {
        var methods = new List<string?>();
        var recorder = new Recorder
        {
            Answer = (request, attempt) =>
            {
                request.Options.TryGetValue(new HttpRequestOptionsKey<string>(HttpRequestMessageOptions.MethodName), out var method);
                methods.Add(method);
                return attempt % 2 == 1 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.NotFound;
            }
        };
        await using var provider = BuildProvider(CreateConfiguration(("UseSecureAccess", "true")), recorder);
        var client = provider.GetRequiredService<IDeliveryClient>();

        await client.GetItem("x").ExecuteAsync();
        await client.GetItems().ExecuteAsync();
        await client.GetItemsFeed().ExecuteAsync();
        await client.GetType("x").ExecuteAsync();
        await client.GetTypes().ExecuteAsync();
        await client.GetContentElement("x", "y").ExecuteAsync();
        await client.GetTaxonomy("x").ExecuteAsync();
        await client.GetTaxonomies().ExecuteAsync();
        await client.GetLanguages().ExecuteAsync();
        await client.GetItemUsedIn("x").ExecuteAsync();
        await client.GetAssetUsedIn("x").ExecuteAsync();

        var contract = typeof(IDeliveryApi)
            .GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
            .Select(method => method.Name);
        Assert.Equal(contract.SelectMany(name => new[] { name, name }).Order(), methods.Order());
        Assert.All(recorder.Sent, sent =>
        {
            Assert.StartsWith($"{DefaultProduction}/{EnvironmentId}/", sent.Uri);
            Assert.Equal($"Bearer {SecureKey}", sent.Authorization);
        });
    }

    [Theory]
    [InlineData(false, "")]
    [InlineData(true, "?system.type%5Beq%5D=article")]
    public async Task ReloadBetweenAttempts_RetryIsBuiltFromTheNewOptionsOnly(bool filtered, string query)
    {
        var configuration = CreateConfiguration(("UseSecureAccess", "true"), ("ProductionEndpoint", CustomA + "/old"));
        var recorder = new Recorder
        {
            Answer = (_, attempt) =>
            {
                if (attempt > 1)
                {
                    return HttpStatusCode.NotFound;
                }

                Reload(configuration, ("EnvironmentId", OtherEnvironmentId), ("ProductionEndpoint", CustomB + "/new"), ("SecureAccessApiKey", "rotated.access.key"));
                return HttpStatusCode.ServiceUnavailable;
            }
        };
        await using var provider = BuildProvider(configuration, recorder);
        var items = provider.GetRequiredService<IDeliveryClient>().GetItems();

        await (filtered ? items.Where(f => f.System("type").IsEqualTo("article")) : items).ExecuteAsync();

        Assert.Equal(
            [
                ($"{CustomA}/{EnvironmentId}/old/items{query}", $"Bearer {SecureKey}"),
                ($"{CustomB}/{OtherEnvironmentId}/new/items{query}", "Bearer rotated.access.key")
            ],
            recorder.Sent);
    }

    [Fact]
    public async Task SecureAccessTurnedOffBetweenAttempts_RetryCarriesNoKey()
    {
        var configuration = CreateConfiguration(("UseSecureAccess", "true"));
        var recorder = new Recorder
        {
            Answer = (_, attempt) =>
            {
                if (attempt > 1)
                {
                    return HttpStatusCode.NotFound;
                }

                Reload(configuration, ("UseSecureAccess", "false"));
                return HttpStatusCode.ServiceUnavailable;
            }
        };
        await using var provider = BuildProvider(configuration, recorder);

        await provider.GetRequiredService<IDeliveryClient>().GetItems().ExecuteAsync();

        Assert.Equal([$"Bearer {SecureKey}", null], recorder.Sent.Select(sent => sent.Authorization));
    }

    [Fact]
    public async Task ReloadBetweenAttemptsOfACacheFill_KeepsTheOptionsThatAdmittedIt()
    {
        var configuration = CreateConfiguration(("UseSecureAccess", "true"), ("ProductionEndpoint", CustomA));
        var recorder = new Recorder
        {
            Answer = (_, attempt) =>
            {
                if (attempt > 1)
                {
                    return HttpStatusCode.NotFound;
                }

                Reload(configuration, ("EnvironmentId", OtherEnvironmentId), ("ProductionEndpoint", CustomB), ("SecureAccessApiKey", "rotated.access.key"));
                return HttpStatusCode.ServiceUnavailable;
            }
        };
        await using var provider = BuildProvider(configuration, recorder, d => d.UseMemoryCache());

        await provider.GetRequiredService<IDeliveryClient>().GetItems<IDynamicElements>().ExecuteAsync();

        Assert.Equal(Enumerable.Repeat(($"{CustomA}/{EnvironmentId}/items", (string?)$"Bearer {SecureKey}"), 2), recorder.Sent);
    }

    [Theory]
    [InlineData("https://other.example.com/hook?token=1", null)]
    [InlineData("https://other.example.com/hook?token=1", typeof(IDisposable))]
    [InlineData(DefaultProduction + "/hook", null)]
    public async Task ApplicationsOwnRequest_LeavesWithoutTheKey(string uri, Type? refitInterface)
    {
        var recorder = new Recorder();
        await using var provider = BuildProvider(CreateConfiguration(("UseSecureAccess", "true")), recorder);
        using var httpClient = provider.GetRequiredService<IHttpClientFactory>().CreateClient("Kontent.Ai.Delivery.HttpClient.Default");
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "the-applications-own");
        if (refitInterface is not null)
        {
            request.Options.Set(new HttpRequestOptionsKey<Type>(HttpRequestMessageOptions.InterfaceType), refitInterface);
        }

        using var response = await httpClient.SendAsync(request);

        Assert.Equal([(uri, null)], recorder.Sent);
    }

    /// <summary>
    /// The primary handler follows a redirect below the authentication handler and leaves the redirect's URI on the
    /// request, so the retry must not start from it.
    /// </summary>
    [Fact]
    public async Task Redirect_TargetGetsNoKey_AndTheRetryStartsFromTheEndpointAgain()
    {
        await using var target = new LoopbackServer(_ => "503 Service Unavailable");
        await using var endpoint = new LoopbackServer(attempt => attempt == 1
            ? $"302 Found\r\nLocation: {target.Address}/elsewhere"
            : "404 Not Found");
        var configuration = CreateConfiguration(("UseSecureAccess", "true"), ("ProductionEndpoint", endpoint.Address));
        await using var provider = BuildProvider(configuration, primaryHandler: null);

        await provider.GetRequiredService<IDeliveryClient>().GetItems().ExecuteAsync();

        Assert.Equal(Enumerable.Repeat(($"/{EnvironmentId}/items", (string?)$"Bearer {SecureKey}"), 2), endpoint.Received);
        Assert.Equal([("/elsewhere", null)], target.Received);
    }

    private static IConfigurationRoot CreateConfiguration(params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
        configuration["EnvironmentId"] = EnvironmentId;
        configuration["SecureAccessApiKey"] = SecureKey;
        configuration["PreviewApiKey"] = PreviewKey;
        Reload(configuration, settings);
        return configuration;
    }

    private static void Reload(IConfigurationRoot configuration, params (string Key, string Value)[] settings)
    {
        foreach (var (key, value) in settings)
        {
            configuration[key] = value;
        }

        configuration.Reload();
    }

    private static ServiceProvider BuildProvider(
        IConfiguration configuration,
        HttpMessageHandler? primaryHandler,
        Action<IDeliveryClientBuilder>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddDeliveryClient(d =>
        {
            d.Options.Bind(configuration);
            d.TuneRetry(retry => retry.Delay = TimeSpan.FromMilliseconds(1));
            if (primaryHandler is not null)
            {
                d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => primaryHandler);
            }

            configure?.Invoke(d);
        });
        return services.BuildServiceProvider();
    }

    private sealed class Recorder : HttpMessageHandler
    {
        public List<(string Uri, string? Authorization)> Sent { get; } = [];

        public Func<HttpRequestMessage, int, HttpStatusCode> Answer { get; init; } = (_, _) => HttpStatusCode.NotFound;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Sent.Add((request.RequestUri!.AbsoluteUri, request.Headers.Authorization?.ToString()));
            return Task.FromResult(new HttpResponseMessage(Answer(request, Sent.Count)) { RequestMessage = request });
        }
    }

    /// <summary>Answers each request with a status line, and headers if any, from the number of the request.</summary>
    private sealed class LoopbackServer : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = new();
        private readonly Task _serving;

        public LoopbackServer(Func<int, string> answer)
        {
            _listener.Start();
            Address = $"http://{_listener.LocalEndpoint}";
            _serving = ServeAsync(answer);
        }

        public string Address { get; }

        public List<(string Target, string? Authorization)> Received { get; } = [];

        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync();
            await _serving.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            _listener.Dispose();
            _stop.Dispose();
        }

        private async Task ServeAsync(Func<int, string> answer)
        {
            while (!_stop.IsCancellationRequested)
            {
                using var connection = await _listener.AcceptTcpClientAsync(_stop.Token);
                await using var stream = connection.GetStream();
                using var reader = new StreamReader(stream);

                var target = (await reader.ReadLineAsync(_stop.Token))!.Split(' ')[1];
                string? authorization = null;
                while (await reader.ReadLineAsync(_stop.Token) is { Length: > 0 } header)
                {
                    if (header.StartsWith("Authorization: ", StringComparison.OrdinalIgnoreCase))
                    {
                        authorization = header["Authorization: ".Length..];
                    }
                }

                Received.Add((target, authorization));
                await stream.WriteAsync(
                    Encoding.ASCII.GetBytes($"HTTP/1.1 {answer(Received.Count)}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"),
                    _stop.Token);
            }
        }
    }
}
