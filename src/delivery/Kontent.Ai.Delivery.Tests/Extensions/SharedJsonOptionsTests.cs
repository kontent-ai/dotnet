using System.Text.Json;
using Kontent.Ai.Delivery.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Kontent.Ai.Delivery.Tests.Extensions;

/// <summary>
/// Registering <see cref="JsonSerializerOptions"/> is an ordinary thing for an application to do, and it
/// must not reach the SDK, whose element values are read with converters of its own.
/// </summary>
public class SharedJsonOptionsTests
{
    private const string EnvironmentId = "d79786fb-042c-47ec-8e5c-beaf93e38b84";

    [Fact]
    public void ApplicationRegistration_IsStillTheOneTheApplicationResolves()
    {
        var applicationOptions = new JsonSerializerOptions { WriteIndented = true };

        using var provider = BuildProvider(applicationOptions);

        Assert.Same(applicationOptions, provider.GetRequiredService<JsonSerializerOptions>());
    }

    [Fact]
    public void Sdk_DoesNotUseTheOptionsTheApplicationRegisters()
    {
        var applicationOptions = new JsonSerializerOptions();

        using var provider = BuildProvider(applicationOptions);

        Assert.NotSame(applicationOptions, provider.GetRequiredService<DeliveryJsonOptions>().Value);
    }

    private static ServiceProvider BuildProvider(JsonSerializerOptions applicationOptions)
    {
        var services = new ServiceCollection();
        services.AddSingleton(applicationOptions);
        services.AddDeliveryClient(d => d.Options.Configure(o => o.EnvironmentId = EnvironmentId));

        return services.BuildServiceProvider();
    }
}
