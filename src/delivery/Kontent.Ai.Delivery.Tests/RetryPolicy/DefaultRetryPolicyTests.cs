using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;
using Polly;
using Polly.Retry;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.RetryPolicy;

public class DefaultRetryPolicyTests
{
    [Fact]
    public async Task UntunedClient_RetriesUpToTheDefaultLimit()
    {
        Assert.Equal(1 + 3, await CountAttemptsAsync());
    }

    [Fact]
    public async Task ConfigureResilience_ReplacesTheDefaultRetry()
    {
        var attempts = await CountAttemptsAsync(d => d.ConfigureResilience(pipeline => pipeline.AddRetry(
            new RetryStrategyOptions<HttpResponseMessage>
            {
                MaxRetryAttempts = 1,
                Delay = TimeSpan.Zero,
                ShouldHandle = args => ValueTask.FromResult(args.Outcome.Result?.StatusCode == HttpStatusCode.TooManyRequests)
            })));

        Assert.Equal(1 + 1, attempts);
    }

    private static async Task<int> CountAttemptsAsync(Action<IDeliveryClientBuilder>? configure = null)
    {
        var attempts = 0;
        using var http = new MockHttpMessageHandler();
        http.When("*").Respond(_ =>
        {
            attempts++;
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.Zero);
            return response;
        });
        using var client = DeliveryClient.Create(d =>
        {
            d.Options.Configure(options => options.EnvironmentId = Guid.NewGuid().ToString());
            d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => http);
            configure?.Invoke(d);
        });

        var result = await client.GetLanguages().ExecuteAsync();

        Assert.Equal(HttpStatusCode.TooManyRequests, result.StatusCode);
        return attempts;
    }
}
