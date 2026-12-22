namespace Kontent.Ai.Subscription.Api;

internal interface ISubscriptionApi
{
    [Get("/datacenters")]
    Task<IApiResponse<IReadOnlyList<DatacenterModel>>> ListDatacentersAsync(CancellationToken cancellationToken);
}
