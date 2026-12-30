using System.ComponentModel.DataAnnotations;
using AngleSharp.Html.Parser;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Api;
using Kontent.Ai.Delivery.Caching;
using Kontent.Ai.Delivery.ContentItems;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Retry;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.Extensions;

public class ServiceCollectionsExtensionsTests
{
    private const string EnvironmentId = "d79786fb-042c-47ec-8e5c-beaf93e38b84";

    private readonly ServiceCollection _serviceCollection = [];

    [Fact]
    public void AddDeliveryClient_NullArguments_ThrowArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => _serviceCollection.AddDeliveryClient((DeliveryOptions)null!));
        Assert.Throws<ArgumentNullException>(() => _serviceCollection.AddDeliveryClient((Action<IDeliveryClientBuilder>)null!));
        Assert.Throws<ArgumentNullException>(() => _serviceCollection.AddDeliveryClient("production", (Action<IDeliveryClientBuilder>)null!));
    }

    [Fact]
    public void AddDeliveryClient_RegistersTheDefaultServices()
    {
        AddClient("Default");
        using var provider = _serviceCollection.BuildServiceProvider();

        Assert.IsType<TypeProvider>(provider.GetRequiredService<ITypeProvider>());
        Assert.IsType<HtmlParser>(provider.GetRequiredService<IHtmlParser>());
        Assert.NotNull(provider.GetRequiredService<IDeliveryApi>());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AddDeliveryClient_InvokesConfigureResilienceOnlyWhenEnabled(bool enableResilience)
    {
        var invoked = false;
        _serviceCollection.AddDeliveryClient(
            new DeliveryOptions { EnvironmentId = EnvironmentId, EnableResilience = enableResilience },
            d => d.ConfigureResilience(_ => invoked = true));
        using var provider = _serviceCollection.BuildServiceProvider();

        // Resolving the typed client forces the HttpClient pipeline to be built.
        _ = provider.GetRequiredService<IDeliveryApi>();

        Assert.Equal(enableResilience, invoked);
    }

    [Fact]
    public void AddDeliveryClient_DuplicateClientName_ThrowsInvalidOperationException()
    {
        AddClient("duplicate");

        var exception = Assert.Throws<InvalidOperationException>(() => AddClient("duplicate"));

        Assert.Contains("already been registered", exception.Message);
        Assert.Contains("Kontent.Ai.Delivery.HttpClient.duplicate", exception.Message);
    }

    [Fact]
    public void AddDeliveryClient_DefaultAfterANamedClient_StaysSeparateFromIt()
    {
        AddClient("production");
        AddClient("Default", d => d.Options.Configure(o => o.DefaultRenditionPreset = "default"));
        using var provider = _serviceCollection.BuildServiceProvider();

        Assert.Same(ResolveClient(provider, "Default"), provider.GetRequiredService<IDeliveryClient>());
        Assert.NotSame(ResolveClient(provider, "production"), provider.GetRequiredService<IDeliveryClient>());
        Assert.Null(provider.GetRequiredService<IOptionsMonitor<DeliveryOptions>>().Get("production").DefaultRenditionPreset);
    }

    // A tab is as invisible at the point of failure as a space.
    [Fact]
    public void AddDeliveryClient_NameContainingATab_ThrowsArgumentException()
    {
        var exception = Assert.Throws<ArgumentException>(() => AddClient("name\twith\ttabs"));

        Assert.Contains("Client name cannot contain whitespace", exception.Message);
        Assert.Contains("Use underscores or hyphens instead", exception.Message);
    }

    public enum Cache { Memory, Hybrid, Custom }

    [Theory]
    [InlineData(Cache.Memory, CacheStorageMode.HydratedObject)]
    [InlineData(Cache.Hybrid, CacheStorageMode.RawJson)]
    public void BuiltInCache_NamedClient_ReachesThatClientOnly(Cache cache, CacheStorageMode storageMode)
    {
        AddClient("production", d => Use(d, cache));
        AddClient("preview");
        using var provider = _serviceCollection.BuildServiceProvider();

        var manager = provider.GetRequiredKeyedService<IDeliveryCacheManager>("production");

        Assert.Equal(storageMode, manager.StorageMode);
        Assert.IsAssignableFrom<IDeliveryCachePurger>(manager);
        Assert.Same(manager, ResolveClient(provider, "production").CacheManager);
        Assert.Null(ResolveClient(provider, "preview").CacheManager);
        Assert.Null(provider.GetService<IDeliveryCacheManager>());
    }

    [Fact]
    public void UseCacheManager_DefaultClient_RegistersTheManagerUnkeyedToo()
    {
        // The route a webhook handler takes for the default client: IDeliveryCacheManager, no key.
        AddClient("Default", d => Use(d, Cache.Custom));
        using var provider = _serviceCollection.BuildServiceProvider();

        var manager = Assert.IsType<TestCustomCacheManager>(provider.GetRequiredService<IDeliveryCacheManager>());
        Assert.Same(manager, ResolveClient(provider, "Default").CacheManager);
    }

    [Theory]
    [InlineData(Cache.Hybrid, Cache.Memory)]
    [InlineData(Cache.Memory, Cache.Hybrid)]
    [InlineData(Cache.Memory, Cache.Custom)]
    [InlineData(Cache.Custom, Cache.Memory)]
    public void Cache_ConfiguredTwice_TheLastOneReplacesTheFirst(Cache first, Cache last)
    {
        AddClient("production", d =>
        {
            Use(d, first);
            Use(d, last);
        });

        // The container resolves the last registration anyway, so only the count shows a leftover.
        Assert.Single(_serviceCollection, d => d.ServiceType == typeof(IDeliveryCacheManager) && Equals(d.ServiceKey, "production"));

        using var provider = _serviceCollection.BuildServiceProvider();
        var manager = provider.GetRequiredKeyedService<IDeliveryCacheManager>("production");
        Assert.Equal(last is Cache.Custom, manager is TestCustomCacheManager);
        if (last is not Cache.Custom)
        {
            Assert.Equal(last is Cache.Memory ? CacheStorageMode.HydratedObject : CacheStorageMode.RawJson, manager.StorageMode);
        }
    }

    [Fact]
    public async Task UseMemoryCache_DefaultClient_AddsNoClientNameToTheKeys()
    {
        AddClient("Default", d => d.UseMemoryCache(opts => opts.DefaultExpiration = TimeSpan.FromMinutes(5)));

        using var provider = _serviceCollection.BuildServiceProvider();
        var manager = provider.GetRequiredKeyedService<IDeliveryCacheManager>("Default");
        var sharedMemoryCache = provider.GetRequiredService<IMemoryCache>();
        // Same environment, no client name: the default client adds nothing of its own, so this manager
        // sees its entries. A named client would prefix them and this would miss.
        using var unprefixedManager = FusionCacheManager.CreateMemory(
            sharedMemoryCache,
            new DeliveryCacheOptions
            {
                KeyPrefix = string.Empty,
                DefaultExpiration = TimeSpan.FromMinutes(5)
            },
            environmentId: EnvironmentId);

        await manager.GetOrSetAsync(
            "prefix-check",
            _ => Task.FromResult<CacheEntry<string>?>(
                new CacheEntry<string>("cached-value", Array.Empty<string>())));

        var factoryCalled = false;
        var cached = await unprefixedManager.GetOrSetAsync<string>(
            "prefix-check",
            _ =>
            {
                factoryCalled = true;
                return Task.FromResult<CacheEntry<string>?>(null);
            });

        Assert.False(factoryCalled);
        Assert.Equal("cached-value", cached?.Value);
    }

    public enum Callback { Options, ServiceProvider }

    [Theory]
    [InlineData(Cache.Memory, Callback.Options, null, "second")]
    [InlineData(Cache.Memory, Callback.Options, "shared", "first")]
    [InlineData(Cache.Memory, Callback.ServiceProvider, null, "second")]
    [InlineData(Cache.Hybrid, Callback.ServiceProvider, null, "second")]
    public async Task BuiltInCache_NamedClientsInOneEnvironment_ShareEntriesOnlyUnderOneKeyPrefix(
        Cache cache, Callback callback, string? keyPrefix, string expected)
    {
        _serviceCollection.AddDistributedMemoryCache();
        AddClient("client1", UseCache);
        AddClient("client2", UseCache);
        using var provider = _serviceCollection.BuildServiceProvider();

        await GetOrStoreAsync("client1", "first");
        var second = await GetOrStoreAsync("client2", "second");

        Assert.Equal(expected, second?.Value);

        void UseCache(IDeliveryClientBuilder d) => _ = (cache, callback) switch
        {
            (Cache.Hybrid, _) => d.UseHybridCache((_, opts) => opts.KeyPrefix = keyPrefix),
            (_, Callback.ServiceProvider) => d.UseMemoryCache((_, opts) => opts.KeyPrefix = keyPrefix),
            _ => d.UseMemoryCache(opts => opts.KeyPrefix = keyPrefix),
        };

        Task<CacheResult<string>?> GetOrStoreAsync(string client, string value)
            => provider.GetRequiredKeyedService<IDeliveryCacheManager>(client)
                .GetOrSetAsync("key", _ => Task.FromResult<CacheEntry<string>?>(new CacheEntry<string>(value, [])));
    }

    [Fact]
    public void BuiltInCache_NullArguments_ThrowArgumentNullException()
    {
        Action<IServiceProvider, DeliveryCacheOptions> configure = null!;

        Assert.Throws<ArgumentNullException>(() => ((IDeliveryClientBuilder)null!).UseMemoryCache());
        Assert.Throws<ArgumentNullException>(() => ((IDeliveryClientBuilder)null!).UseHybridCache());
        Assert.Throws<ArgumentNullException>(() => _serviceCollection.AddDeliveryClient("memory", d => d.UseMemoryCache(configure)));
        Assert.Throws<ArgumentNullException>(() => _serviceCollection.AddDeliveryClient("hybrid", d => d.UseHybridCache(configure)));
    }

    [Fact]
    public void UseMemoryCache_InvalidDefaultExpiration_ThrowsAtRegistration()
        => Assert.Throws<ValidationException>(() =>
            AddClient("production", d => d.UseMemoryCache(opts => opts.DefaultExpiration = TimeSpan.Zero)));

    [Fact]
    public void UseMemoryCache_InvalidEagerRefreshThreshold_ThrowsAtRegistration()
        => Assert.Throws<ValidationException>(() =>
            AddClient("production", d => d.UseMemoryCache(opts => opts.EagerRefreshThreshold = 1.5f)));

    [Fact]
    public void UseHybridCache_NegativeJitter_ThrowsAtRegistration()
        => Assert.Throws<ValidationException>(() =>
            AddClient("production", d => d.UseHybridCache(opts => opts.JitterMaxDuration = TimeSpan.FromMilliseconds(-1))));

    private sealed record CacheSettings(TimeSpan Expiration);

    [Theory]
    [InlineData(Cache.Memory)]
    [InlineData(Cache.Hybrid)]
    public void BuiltInCache_ServiceProviderCallback_RunsAndValidatesOnResolution(Cache cache)
    {
        var invoked = false;
        _serviceCollection.AddDistributedMemoryCache();
        _serviceCollection.AddSingleton(new CacheSettings(TimeSpan.Zero));
        AddClient("production", d => _ = cache is Cache.Memory ? d.UseMemoryCache(Configure) : d.UseHybridCache(Configure));
        using var provider = _serviceCollection.BuildServiceProvider();
        Assert.False(invoked);

        // The invalid value comes from the container, so the failure shows the callback's result is the one used.
        Assert.Throws<ValidationException>(() => provider.GetRequiredKeyedService<IDeliveryCacheManager>("production"));
        Assert.True(invoked);

        void Configure(IServiceProvider sp, DeliveryCacheOptions options)
        {
            invoked = true;
            options.DefaultExpiration = sp.GetRequiredService<CacheSettings>().Expiration;
        }
    }

    // The HttpClient ceiling is the only thing bounding a request when the default resilience pipeline -
    // which carries the per-attempt timeout - is not the one installed.
    [Theory]
    [InlineData("default", null)]
    [InlineData("disabled", 100)]
    [InlineData("custom", 100)]
    public void AddDeliveryClient_LiftsTheHttpClientCeilingOnlyForTheDefaultResilience(string resilience, int? expectedSeconds)
    {
        AddClient("production", d =>
        {
            d.Options.Configure(o => o.EnableResilience = resilience != "disabled");
            if (resilience == "custom")
            {
                d.ConfigureResilience(builder => builder.AddRetry(new RetryStrategyOptions<HttpResponseMessage>()));
            }
        });
        using var provider = _serviceCollection.BuildServiceProvider();

        using var httpClient = provider.GetRequiredService<IHttpClientFactory>().CreateClient("Kontent.Ai.Delivery.HttpClient.production");

        Assert.Equal(expectedSeconds is { } seconds ? TimeSpan.FromSeconds(seconds) : Timeout.InfiniteTimeSpan, httpClient.Timeout);
    }

    [Fact]
    public void AddDeliveryClient_KeepsThePooledPrimaryHandler()
    {
        // Refit's registration installs a plain HttpClientHandler as the primary. The SDK's connection
        // recycling runs after it and must be what sits at the bottom of the chain.
        AddClient("production");
        using var provider = _serviceCollection.BuildServiceProvider();

        var primary = Assert.IsType<SocketsHttpHandler>(ResolvePrimaryHandler(provider, "production"));
        Assert.Equal(TimeSpan.FromMinutes(2), primary.PooledConnectionLifetime);
    }

    [Fact]
    public void AddDeliveryClient_TheConsumersHttpClientChainRunsLast()
    {
        var marker = new HttpClientHandler();
        AddClient("production", d => d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => marker));
        using var provider = _serviceCollection.BuildServiceProvider();

        Assert.Same(marker, ResolvePrimaryHandler(provider, "production"));
    }

    // The instance overload copies when the options are first built, not at registration.
    [Fact]
    public void AddDeliveryClient_WithOptionsInstance_CopiesWhenTheOptionsAreFirstBuilt()
    {
        var options = new DeliveryOptions { EnvironmentId = EnvironmentId };
        var replacement = Guid.NewGuid().ToString();
        _serviceCollection.AddDeliveryClient(options);

        options.EnvironmentId = replacement;                      // before the first read: included
        using var provider = _serviceCollection.BuildServiceProvider();
        var monitor = provider.GetRequiredService<IOptionsMonitor<DeliveryOptions>>();
        Assert.Equal(replacement, monitor.Get("Default").EnvironmentId);

        options.EnvironmentId = Guid.NewGuid().ToString();        // after it: not
        Assert.Equal(replacement, monitor.Get("Default").EnvironmentId);
    }

    [Fact]
    public void AddDeliveryClient_WithOptionsInstance_AppliesTheCallbackOnTop()
    {
        _serviceCollection.AddDeliveryClient(
            new DeliveryOptions { EnvironmentId = EnvironmentId, DefaultRenditionPreset = "instance" },
            d => d.Options.Configure(o => o.DefaultRenditionPreset = "callback"));
        using var provider = _serviceCollection.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptionsMonitor<DeliveryOptions>>().Get("Default");

        Assert.Equal(EnvironmentId, options.EnvironmentId);
        Assert.Equal("callback", options.DefaultRenditionPreset);
    }

    [Fact]
    public async Task AddDeliveryClient_BindConfiguration_BindsTheSectionTheClientSendsTo()
    {
        using var mockHttp = new MockHttpMessageHandler();
        var itemsJson = await File.ReadAllTextAsync(Path.Combine(Environment.CurrentDirectory, "Fixtures", "DeliveryClient", "items.json"));
        mockHttp.Expect(HttpMethod.Get, $"https://deliver.kontent.ai/{EnvironmentId}/items").Respond("application/json", itemsJson);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Delivery:EnvironmentId"] = EnvironmentId })
            .Build();
        _serviceCollection.AddSingleton<IConfiguration>(configuration);
        _serviceCollection.AddDeliveryClient(d =>
        {
            d.Options.BindConfiguration("Delivery");
            d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mockHttp);
        });
        using var provider = _serviceCollection.BuildServiceProvider();

        var result = await provider.GetRequiredService<IDeliveryClient>().GetItems().ExecuteAsync();

        Assert.True(result.IsSuccess);
        mockHttp.VerifyNoOutstandingExpectation();
    }

    private void AddClient(string name, Action<IDeliveryClientBuilder>? configure = null)
        => _serviceCollection.AddDeliveryClient(name, d =>
        {
            d.Options.Configure(o => o.EnvironmentId = EnvironmentId);
            configure?.Invoke(d);
        });

    private static void Use(IDeliveryClientBuilder builder, Cache cache)
    {
        builder.Services.AddDistributedMemoryCache();
        _ = cache switch
        {
            Cache.Memory => builder.UseMemoryCache(),
            Cache.Hybrid => builder.UseHybridCache(),
            _ => builder.UseCacheManager(_ => new TestCustomCacheManager())
        };
    }

    private static DeliveryClient ResolveClient(IServiceProvider provider, string name)
        => Assert.IsType<DeliveryClient>(provider.GetRequiredService<IDeliveryClientFactory>().Get(name));

    private static HttpMessageHandler ResolvePrimaryHandler(IServiceProvider provider, string name)
    {
        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler($"Kontent.Ai.Delivery.HttpClient.{name}");
        while (handler is DelegatingHandler { InnerHandler: { } inner })
        {
            handler = inner;
        }

        return handler;
    }

    private sealed class TestCustomCacheManager : IDeliveryCacheManager
    {
        public async Task<CacheResult<T>?> GetOrSetAsync<T>(
            string cacheKey,
            Func<CancellationToken, Task<CacheEntry<T>?>> factory,
            TimeSpan? expiration = null,
            CancellationToken cancellationToken = default) where T : class
        {
            var entry = await factory(cancellationToken);
            if (entry is null)
                return null;
            return new CacheResult<T>(entry.Value, entry.Dependencies.ToArray());
        }

        public Task<bool> InvalidateAsync(string[] dependencyKeys, CancellationToken cancellationToken = default)
            => Task.FromResult(true);
    }
}
