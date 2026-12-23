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

    private static async IAsyncEnumerable<DeliveryPage<string>> SecondPageNeverArrives(
        TaskCompletionSource<CancellationToken> secondFetch,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        yield return new DeliveryPage<string> { Items = ["a"], ContinuationToken = "token" };

        secondFetch.SetResult(cancellationToken);
        await new TaskCompletionSource().Task.WaitAsync(cancellationToken);
    }
}
