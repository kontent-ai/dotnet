using AwesomeAssertions;
using Kontent.Ai.Delivery.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Kontent.Ai.Delivery.Tests.Factories;

public sealed class DeliveryClientFactoryTests : IDisposable
{
    private readonly ServiceProvider _provider;
    private readonly IDeliveryClientFactory _factory;

    public DeliveryClientFactoryTests()
    {
        var services = new ServiceCollection();
        services.AddDeliveryClient(d => d.Options.Configure(o => o.EnvironmentId = Guid.NewGuid().ToString()));
        services.AddDeliveryClient("test", d => d.Options.Configure(o => o.EnvironmentId = Guid.NewGuid().ToString()));
        _provider = services.BuildServiceProvider();
        _factory = _provider.GetRequiredService<IDeliveryClientFactory>();
    }

    public void Dispose() => _provider.Dispose();

    [Fact]
    public void NamedClient_IsOneInstanceThroughEveryRoute()
    {
        var client = _factory.Get("test");

        client.Should().NotBeNull();
        _factory.Get("test").Should().BeSameAs(client);
        _factory.TryGet("test").Should().BeSameAs(client);
        _provider.GetRequiredKeyedService<IDeliveryClient>("test").Should().BeSameAs(client);
    }

    [Fact]
    public void DefaultClient_IsOneInstanceThroughEveryRoute()
    {
        var client = _provider.GetRequiredService<IDeliveryClient>();

        client.Should().BeOfType<DeliveryClient>();
        _factory.Get().Should().BeSameAs(client);
        _factory.Get("Default").Should().BeSameAs(client);
    }

    [Fact]
    public void Get_DifferentNames_ReturnsDistinctClients()
        => _factory.Get("test").Should().NotBeSameAs(_factory.Get());

    [Fact]
    public void Get_UnknownName_Throws()
    {
        var act = () => _factory.Get("nonexistent");

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*No delivery client registered with name 'nonexistent'*AddDeliveryClient*");
    }

    [Fact]
    public void Get_NoDefaultClient_Throws()
    {
        var services = new ServiceCollection();
        services.AddDeliveryClient("test", d => d.Options.Configure(o => o.EnvironmentId = Guid.NewGuid().ToString()));
        using var provider = services.BuildServiceProvider();

        var act = () => provider.GetRequiredService<IDeliveryClientFactory>().Get();

        act.Should().Throw<InvalidOperationException>().WithMessage("*No default delivery client registered*");
    }

    [Fact]
    public void TryGet_UnknownName_ReturnsNull()
        => _factory.TryGet("nonexistent").Should().BeNull();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void GetAndTryGet_BlankName_Throw(string? name)
    {
        var get = () => _factory.Get(name!);
        var tryGet = () => _factory.TryGet(name!);

        get.Should().Throw<ArgumentException>();
        tryGet.Should().Throw<ArgumentException>();
    }
}
