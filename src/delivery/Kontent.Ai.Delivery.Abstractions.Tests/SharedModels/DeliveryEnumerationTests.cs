using System.Runtime.CompilerServices;

namespace Kontent.Ai.Delivery.Abstractions.Tests.SharedModels;

public class DeliveryEnumerationTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task TwoLiveTokens_ThePageSourceSeesEitherOneFire(bool asPages, bool requestTokenFires)
    {
        using var requestToken = new CancellationTokenSource();
        using var enumerationToken = new CancellationTokenSource();
        var secondFetch = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var enumeration = new DeliveryEnumeration<string>((_, token) => SecondPageNeverArrives(secondFetch, token), requestToken.Token);

        var walk = asPages
            ? enumeration.AsPages().CountAsync(enumerationToken.Token).AsTask()
            : enumeration.CountAsync(enumerationToken.Token).AsTask();
        var seen = await secondFetch.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(seen.IsCancellationRequested);

        await (requestTokenFires ? requestToken : enumerationToken).CancelAsync();

        Assert.True(seen.IsCancellationRequested);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => walk.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task OverlappingWalksOfOnePageView_EndingOneLeavesTheOtherCancellable()
    {
        using var requestToken = new CancellationTokenSource();
        using var firstToken = new CancellationTokenSource();
        using var secondToken = new CancellationTokenSource();
        var seen = new List<CancellationToken>();
        var pages = new DeliveryEnumeration<string>((_, token) => TwoPages(seen, token), requestToken.Token).AsPages();

        await using var first = pages.GetAsyncEnumerator(firstToken.Token);
        await first.MoveNextAsync();
        await using var second = pages.GetAsyncEnumerator(secondToken.Token);
        await second.MoveNextAsync();
        await first.DisposeAsync();
        await secondToken.CancelAsync();

        Assert.False(seen[0].IsCancellationRequested);
        Assert.True(seen[1].IsCancellationRequested);
    }

    [Fact]
    public async Task OverlappingWalksOfOnePageView_AFinishedWalkLetsGoOfTheRequestToken()
    {
        using var requestToken = new CancellationTokenSource();
        using var firstToken = new CancellationTokenSource();
        using var secondToken = new CancellationTokenSource();
        var seen = new List<CancellationToken>();
        var pages = new DeliveryEnumeration<string>((_, token) => TwoPages(seen, token), requestToken.Token).AsPages();

        await using var first = pages.GetAsyncEnumerator(firstToken.Token);
        await first.MoveNextAsync();
        await pages.CountAsync(secondToken.Token);
        await requestToken.CancelAsync();

        Assert.True(seen[0].IsCancellationRequested);
        Assert.False(seen[1].IsCancellationRequested);
    }

    private static async IAsyncEnumerable<DeliveryPage<string>> TwoPages(
        List<CancellationToken> seen,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        seen.Add(cancellationToken);
        yield return new DeliveryPage<string> { Items = ["a"], ContinuationToken = "token" };
        await Task.Yield();
        yield return new DeliveryPage<string> { Items = ["b"] };
    }

    private static async IAsyncEnumerable<DeliveryPage<string>> SecondPageNeverArrives(
        TaskCompletionSource<CancellationToken> secondFetch,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        yield return new DeliveryPage<string> { Items = ["a"], ContinuationToken = "token" };

        secondFetch.SetResult(cancellationToken);
        await new TaskCompletionSource().Task.WaitAsync(cancellationToken);
    }
}
