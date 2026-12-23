using Kontent.Ai.Testing;

namespace Kontent.Ai.Subscription.Tests.ApiApproval;

public class PublicApiApprovalTests
{
    [Fact]
    public Task SubscriptionPublicApi_ShouldNotChangeUnexpectedly()
        => Verifier.Verify(PublicApiApproval.Surface(typeof(ISubscriptionClient).Assembly));
}
