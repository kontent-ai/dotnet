using Kontent.Ai.Delivery.Api.QueryBuilders.Helpers;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Api.QueryBuilders;

/// <inheritdoc cref="ITypeElementQuery"/>
internal sealed class TypeElementQuery(
    IDeliveryApi api,
    string contentTypeCodename,
    string elementCodename,
    ILogger? logger = null) : ITypeElementQuery
{
    private readonly QueryExecutor _executor = new("TypeElement", $"{contentTypeCodename}/{elementCodename}", logger);
    private bool _waitForLoadingNewContent;

    public ITypeElementQuery WaitForLoadingNewContent(bool enabled = true)
    {
        _waitForLoadingNewContent = enabled;
        return this;
    }

    public async Task<IDeliveryResult<IContentElement>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var policy = new QueryPolicy(_waitForLoadingNewContent);

        return await _executor.ExecuteAsync(
            async token =>
            {
                var response = await api.GetContentElementInternalAsync(
                    contentTypeCodename, elementCodename, policy.WaitHeader, token).ConfigureAwait(false);
                return await response.ToDeliveryResultAsync(logger).ConfigureAwait(false);
            },
            cancellationToken).ConfigureAwait(false);
    }
}
