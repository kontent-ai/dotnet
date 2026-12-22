namespace Kontent.Ai.Subscription;

/// <summary>
/// Client for the Kontent.ai Subscription API.
/// </summary>
/// <remarks>
/// A failed call returns a failed result instead of throwing. Only cancellation, invalid arguments and invalid
/// configuration throw. New API operations are added to this interface in minor releases, so implement it by
/// hand only where that is acceptable.
/// </remarks>
public interface ISubscriptionClient
{
    /// <summary>
    /// Lists the datacenters the subscription can create projects in.
    /// </summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<SubscriptionResult<IReadOnlyList<DatacenterModel>>> ListDatacentersAsync(CancellationToken cancellationToken = default);
}
