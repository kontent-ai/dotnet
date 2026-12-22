using System.Net;
using AwesomeAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Subscription.Tests;

public sealed class SubscriptionClientCreateTests : IDisposable
{
    private readonly MockHttpMessageHandler _http = new();

    public SubscriptionClientCreateTests() => _http.When(TestClient.DatacentersUrl).RespondJson(HttpStatusCode.OK, "[]");

    public void Dispose() => _http.Dispose();

    [Fact]
    public void Create_RejectsNull()
    {
        FluentActions.Invoking(() => SubscriptionClient.Create((Action<ISubscriptionClientBuilder>)null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => SubscriptionClient.Create((SubscriptionOptions)null!)).Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public async Task Create_FromADelegate_Sends()
    {
        using var client = SubscriptionClient.Create(subscription =>
        {
            subscription.Options.Configure(o =>
            {
                o.SubscriptionId = TestClient.SubscriptionId;
                o.ApiKey = TestClient.ApiKey;
            });
            TestClient.UseHandler(subscription, _http);
        });

        (await client.ListDatacentersAsync()).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Create_InvalidOptions_ThrowsAndDisposesThePrivateContainer()
    {
        DisposableProbe? probe = null;

        var act = () => SubscriptionClient.Create(subscription =>
        {
            subscription.Services.AddSingleton(_ => probe = new DisposableProbe());
            subscription.Options.Configure<DisposableProbe>((o, _) => o.SubscriptionId = "not-a-guid");
        });

        act.Should().Throw<OptionsValidationException>();
        probe!.Disposed.Should().BeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Disposal_StopsFurtherRequestsAndCanBeRepeated(bool asynchronously)
    {
        var client = TestClient.Create(_http);
        (await client.ListDatacentersAsync()).IsSuccess.Should().BeTrue();

        for (var i = 0; i < 2; i++)
        {
            if (asynchronously)
            {
                await client.DisposeAsync();
            }
            else
            {
                DisposeSynchronously(client);
            }
        }

        var result = await client.ListDatacentersAsync();
        result.Error!.Exception!.InnerException.Should().BeOfType<ObjectDisposedException>();
    }

    private static void DisposeSynchronously(IDisposable disposable) => disposable.Dispose();

    private sealed class DisposableProbe : IDisposable
    {
        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }
}
