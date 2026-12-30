using System.Net;
using System.Text;
using Kontent.Ai.Delivery.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace Kontent.Ai.Delivery.Tests.QueryBuilders;

/// <summary>
/// A walk can hold two live tokens: the one given to <c>EnumerateAsync</c> and the one given to
/// <c>WithCancellation</c>. Either one firing has to end it, for the item view and the page view alike.
/// </summary>
public class EnumerationCancellationTests
{
    private static readonly TimeSpan Guard = TimeSpan.FromSeconds(10);

    public enum Endpoint { ItemsFeed, ItemUsedIn, AssetUsedIn }

    public enum View { Items, Pages }

    public enum Fires { RequestToken, EnumerationToken }

    [Theory]
    [InlineData(Endpoint.ItemsFeed, View.Items, Fires.RequestToken)]
    [InlineData(Endpoint.ItemsFeed, View.Items, Fires.EnumerationToken)]
    [InlineData(Endpoint.ItemsFeed, View.Pages, Fires.RequestToken)]
    [InlineData(Endpoint.ItemsFeed, View.Pages, Fires.EnumerationToken)]
    [InlineData(Endpoint.ItemUsedIn, View.Items, Fires.RequestToken)]
    [InlineData(Endpoint.ItemUsedIn, View.Items, Fires.EnumerationToken)]
    [InlineData(Endpoint.ItemUsedIn, View.Pages, Fires.RequestToken)]
    [InlineData(Endpoint.ItemUsedIn, View.Pages, Fires.EnumerationToken)]
    [InlineData(Endpoint.AssetUsedIn, View.Items, Fires.RequestToken)]
    [InlineData(Endpoint.AssetUsedIn, View.Items, Fires.EnumerationToken)]
    [InlineData(Endpoint.AssetUsedIn, View.Pages, Fires.RequestToken)]
    [InlineData(Endpoint.AssetUsedIn, View.Pages, Fires.EnumerationToken)]
    public async Task TwoLiveTokens_EitherOneCancelsARequestInFlight(Endpoint endpoint, View view, Fires fires)
    {
        using var requestToken = new CancellationTokenSource();
        using var enumerationToken = new CancellationTokenSource();
        var handler = new SecondRequestHangsHandler();
        var client = CreateClient(handler);

        var walk = WalkAsync(client, endpoint, view, requestToken.Token, enumerationToken.Token);
        await handler.SecondRequestInFlight.WaitAsync(Guard);
        Assert.False(walk.IsCompleted);

        await (fires == Fires.RequestToken ? requestToken : enumerationToken).CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => walk.WaitAsync(Guard));
        Assert.Equal(2, handler.Requests);
    }

    [Theory]
    [InlineData(View.Items, Fires.RequestToken, true)]
    [InlineData(View.Items, Fires.EnumerationToken, true)]
    [InlineData(View.Pages, Fires.RequestToken, true)]
    [InlineData(View.Pages, Fires.EnumerationToken, true)]
    [InlineData(View.Items, Fires.RequestToken, false)]
    [InlineData(View.Items, Fires.EnumerationToken, false)]
    [InlineData(View.Pages, Fires.RequestToken, false)]
    [InlineData(View.Pages, Fires.EnumerationToken, false)]
    public async Task OneTokenAlreadyCancelled_NothingIsRequested(View view, Fires fires, bool otherTokenIsLive)
    {
        using var other = new CancellationTokenSource();
        var cancelledToken = new CancellationToken(canceled: true);
        var otherToken = otherTokenIsLive ? other.Token : CancellationToken.None;
        var handler = new SecondRequestHangsHandler();
        var client = CreateClient(handler);

        var walk = fires == Fires.RequestToken
            ? WalkAsync(client, Endpoint.ItemsFeed, view, cancelledToken, otherToken)
            : WalkAsync(client, Endpoint.ItemsFeed, view, otherToken, cancelledToken);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => walk.WaitAsync(Guard));
        Assert.Equal(0, handler.Requests);
    }

    private static Task WalkAsync(
        IDeliveryClient client, Endpoint endpoint, View view, CancellationToken requestToken, CancellationToken enumerationToken) =>
        endpoint switch
        {
            Endpoint.ItemsFeed => WalkAsync(client.GetItemsFeed().EnumerateAsync(requestToken), view, enumerationToken),
            Endpoint.ItemUsedIn => WalkAsync(client.GetItemUsedIn("parent").EnumerateAsync(requestToken), view, enumerationToken),
            _ => WalkAsync(client.GetAssetUsedIn("asset").EnumerateAsync(requestToken), view, enumerationToken),
        };

    private static Task WalkAsync<T>(DeliveryEnumeration<T> enumeration, View view, CancellationToken enumerationToken) =>
        view == View.Items
            ? enumeration.CountAsync(enumerationToken).AsTask()
            : enumeration.AsPages().CountAsync(enumerationToken).AsTask();

    private static IDeliveryClient CreateClient(HttpMessageHandler handler)
    {
        var services = new ServiceCollection();
        services.AddDeliveryClient(
            new DeliveryOptions { EnvironmentId = Guid.NewGuid().ToString() },
            d => d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => handler));
        return services.BuildServiceProvider().GetRequiredService<IDeliveryClient>();
    }

    // A mock response cannot observe the request's token, and the hanging one has to.
    private sealed class SecondRequestHangsHandler : HttpMessageHandler
    {
        private const string Page = """
            {
              "items": [
                {
                  "system": {
                    "id": "11111111-1111-1111-1111-111111111111",
                    "name": "First",
                    "codename": "first",
                    "language": "default",
                    "type": "article",
                    "collection": "default",
                    "last_modified": "2024-01-01T00:00:00Z",
                    "workflow": "default",
                    "workflow_step": "published"
                  },
                  "elements": {}
                }
              ],
              "modular_content": {}
            }
            """;

        private readonly TaskCompletionSource _secondRequest = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _requests;

        public int Requests => _requests;

        public Task SecondRequestInFlight => _secondRequest.Task;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _requests) > 1)
            {
                _secondRequest.TrySetResult();
                await new TaskCompletionSource().Task.WaitAsync(cancellationToken);
            }

            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = request,
                Content = new StringContent(Page, Encoding.UTF8, "application/json"),
            };
            response.Headers.Add("X-Continuation", "token");
            return response;
        }
    }
}
