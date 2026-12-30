using System.Net;
using Kontent.Ai.Common.Http;
using Kontent.Ai.Delivery.Extensions;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests;

public class TrackingHeaderTests
{
    [Fact]
    public async Task EveryAttempt_CarriesEachTrackingHeaderOnce()
    {
        var sent = new List<(string Sdk, string Source)>();
        using var http = new MockHttpMessageHandler();
        http.When("*").Respond(request =>
        {
            sent.Add((HeaderOf(request, "X-KC-SDKID"), HeaderOf(request, "X-KC-SOURCE")));
            return new HttpResponseMessage(sent.Count == 1 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.NotFound);
        });
        using var client = DeliveryClient.Create(delivery =>
        {
            delivery.Options.Configure(options => options.EnvironmentId = Guid.NewGuid().ToString());
            delivery.HttpClient.ConfigurePrimaryHttpMessageHandler(() => http);
            delivery.TuneRetry(retry => retry.Delay = TimeSpan.Zero);
        });

        await client.GetLanguages().ExecuteAsync();

        // The process resolves its source once, from the stack of whichever request came first, so the value is not fixed here.
        using var reference = new HttpRequestMessage();
        reference.Headers.AddSourceTrackingHeader();
        var expected = (
            $"nuget.org;Kontent.Ai.Delivery;{typeof(DeliveryClient).Assembly.GetProductVersion()}",
            HeaderOf(reference, "X-KC-SOURCE"));
        Assert.Equal([expected, expected], sent);
    }

    [Fact]
    public void GetSource_ReadsTheAttributeOfTheOriginatingAssembly()
    {
        Assert.Equal($"Kontent.Ai.Delivery.Tests;{GetType().Assembly.GetProductVersion()}", HttpRequestHeadersExtensions.GetSource());
    }

    [Fact]
    public void SourceHeader_FromAnExplicitVersion_UsesEveryPartOfTheAttribute()
    {
        var attribute = new DeliverySourceTrackingHeaderAttribute("CustomModule", 1, 2, 3, "beta.1");

        var value = HttpRequestHeadersExtensions.GenerateSourceTrackingHeaderValue(GetType().Assembly, attribute);

        Assert.Equal("CustomModule;1.2.3-beta.1", value);
    }

    [Fact]
    public void SourceHeader_WithoutAnExplicitVersion_UsesTheAssemblyVersion()
    {
        var attribute = new DeliverySourceTrackingHeaderAttribute("Acme.CustomPlugin");

        var value = HttpRequestHeadersExtensions.GenerateSourceTrackingHeaderValue(GetType().Assembly, attribute);

        Assert.Equal($"Acme.CustomPlugin;{GetType().Assembly.GetProductVersion()}", value);
    }

    private static string HeaderOf(HttpRequestMessage request, string name) =>
        request.Headers.TryGetValues(name, out var values) ? string.Join(" | ", values) : "none";
}
