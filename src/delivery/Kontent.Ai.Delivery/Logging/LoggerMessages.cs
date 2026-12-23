using System.Net;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Logging;

/// <summary>
/// High-performance log messages using source generators.
/// </summary>
internal static partial class LoggerMessages
{
    // ========== Query Execution ==========

    [LoggerMessage(
        EventId = LogEventIds.QueryStarting,
        Level = LogLevel.Debug,
        Message = "Starting {QueryType} query for '{Identifier}'")]
    public static partial void QueryStarting(
        ILogger logger,
        string queryType,
        string identifier);

    [LoggerMessage(
        EventId = LogEventIds.QueryCompleted,
        Level = LogLevel.Information,
        Message = "Completed {QueryType} query for '{Identifier}' in {ElapsedMs}ms (Status: {StatusCode}, CacheHit: {CacheHit})")]
    public static partial void QueryCompleted(
        ILogger logger,
        string queryType,
        string identifier,
        long elapsedMs,
        HttpStatusCode statusCode,
        bool cacheHit);

    [LoggerMessage(
        EventId = LogEventIds.QueryFailed,
        Message = "Query {QueryType} failed for '{Identifier}' in {ElapsedMs}ms (Status: {StatusCode}, Error: {ErrorMessage})")]
    public static partial void QueryFailed(
        ILogger logger,
        LogLevel level,
        string queryType,
        string identifier,
        long elapsedMs,
        HttpStatusCode statusCode,
        string? errorMessage,
        Exception? exception);

    [LoggerMessage(
        EventId = LogEventIds.QueryStaleContent,
        Level = LogLevel.Warning,
        Message = "Response contains stale content for '{Identifier}' (X-Stale-Content header present)")]
    public static partial void QueryStaleContent(ILogger logger, string identifier);

    // ========== Cache Operations ==========

    [LoggerMessage(
        EventId = LogEventIds.CacheInvalidateStarting,
        Level = LogLevel.Debug,
        Message = "Invalidating cache entries for {DependencyCount} dependencies")]
    public static partial void CacheInvalidateStarting(ILogger logger, int dependencyCount);

    [LoggerMessage(
        EventId = LogEventIds.CacheInvalidateCompleted,
        Level = LogLevel.Information,
        Message = "Invalidated cache entries for dependency '{DependencyKey}'")]
    public static partial void CacheInvalidateCompleted(ILogger logger, string dependencyKey);

    [LoggerMessage(
        EventId = LogEventIds.CacheInvalidationFailed,
        Level = LogLevel.Warning,
        Message = "Cache invalidation failed for dependencies, stale entries may remain")]
    public static partial void CacheInvalidationFailed(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.CacheInvalidationNotDistributed,
        Level = LogLevel.Warning,
        Message = "Cache invalidation for {DependencyCount} dependencies cleared the memory tier, but a circuit breaker was open and the distributed cache or backplane was skipped for some of them. Retry once the store is back")]
    public static partial void CacheInvalidationNotDistributed(ILogger logger, int dependencyCount);

    [LoggerMessage(
        EventId = LogEventIds.CachePurgeFailed,
        Level = LogLevel.Warning,
        Message = "Cache purge failed, stale entries may remain")]
    public static partial void CachePurgeFailed(ILogger logger, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.CachePurgeNotDistributed,
        Level = LogLevel.Warning,
        Message = "Cache purge cleared the memory tier, but a circuit breaker was open and the distributed cache or backplane was skipped. Retry once the store is back")]
    public static partial void CachePurgeNotDistributed(ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.CacheModularContentParseFailed,
        Level = LogLevel.Warning,
        Message = "Failed to parse modular content JSON for codename '{Codename}', skipping corrupted cache entry")]
    public static partial void CacheModularContentParseFailed(ILogger logger, string codename, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.CacheDeserializationFailed,
        Level = LogLevel.Debug,
        Message = "Failed to deserialize cached value for key '{CacheKey}' (Type: {TypeName})")]
    public static partial void CacheDeserializationFailed(ILogger logger, string cacheKey, string typeName, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.ApiErrorParsingFailed,
        Level = LogLevel.Debug,
        Message = "Failed to parse API error response (URL: {Url}, Status: {StatusCode}, BodyLength: {BodyLength})")]
    public static partial void ApiErrorParsingFailed(ILogger logger, string url, HttpStatusCode statusCode, int bodyLength, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.CachePartialItemsWarning,
        Level = LogLevel.Warning,
        Message = "Partial cache: Only {CachedCount} of {TotalCount} items could be cached. Some items may not be the expected concrete type.")]
    public static partial void CachePartialItemsWarning(ILogger logger, int cachedCount, int totalCount);

    // ========== HTTP Handlers ==========

    [LoggerMessage(
        EventId = LogEventIds.HttpAuthSet,
        Level = LogLevel.Trace,
        Message = "Authentication header set (AuthType: {AuthType}, EnvironmentId: {EnvironmentId})")]
    public static partial void HttpAuthSet(ILogger logger, string authType, string environmentId);

    [LoggerMessage(
        EventId = LogEventIds.HttpAuthCleared,
        Level = LogLevel.Trace,
        Message = "Authentication header cleared (no API key configured)")]
    public static partial void HttpAuthCleared(ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.HttpEndpointRewritten,
        Level = LogLevel.Debug,
        Message = "Request URI rewritten from '{OriginalHost}' to '{NewHost}'")]
    public static partial void HttpEndpointRewritten(ILogger logger, string originalHost, string newHost);

    [LoggerMessage(
        EventId = LogEventIds.HttpEnvironmentIdInjected,
        Level = LogLevel.Trace,
        Message = "Environment ID '{EnvironmentId}' injected into request path")]
    public static partial void HttpEnvironmentIdInjected(ILogger logger, string environmentId);

    [LoggerMessage(
        EventId = LogEventIds.HttpTrackingHeadersAdded,
        Level = LogLevel.Trace,
        Message = "SDK tracking headers added (SDK: {SdkVersion})")]
    public static partial void HttpTrackingHeadersAdded(ILogger logger, string sdkVersion);

    // ========== Content Mapping ==========

    [LoggerMessage(
        EventId = LogEventIds.LinkedItemNotFound,
        Level = LogLevel.Debug,
        Message = "Linked item '{Codename}' not found in modular_content. Check depth parameter of the query.")]
    public static partial void LinkedItemNotFound(ILogger logger, string codename);

    [LoggerMessage(
        EventId = LogEventIds.EmbeddedContentNotFound,
        Level = LogLevel.Debug,
        Message = "Embedded content item '{Codename}' referenced in rich text not found in modular_content. Check depth parameter of the query.")]
    public static partial void EmbeddedContentNotFound(ILogger logger, string codename);

    [LoggerMessage(
        EventId = LogEventIds.CircularReferenceDetected,
        Level = LogLevel.Debug,
        Message = "Circular reference detected for linked item '{Codename}', returning same instance being hydrated")]
    public static partial void CircularReferenceDetected(ILogger logger, string codename);

    [LoggerMessage(
        EventId = LogEventIds.RichTextParsingFailed,
        Level = LogLevel.Error,
        Message = "Rich text parsing failed: HTML document body is null for element '{ElementCodename}'")]
    public static partial void RichTextParsingFailed(ILogger logger, string elementCodename);

    [LoggerMessage(
        EventId = LogEventIds.EmbeddedContentMissingCodename,
        Level = LogLevel.Error,
        Message = "Embedded content element missing 'data-codename' attribute in rich text")]
    public static partial void EmbeddedContentMissingCodename(ILogger logger);

    [LoggerMessage(
        EventId = LogEventIds.RichTextLinkIdParsingFailed,
        Level = LogLevel.Debug,
        Message = "Rich text link 'data-item-id' attribute '{DataItemId}' could not be parsed as GUID")]
    public static partial void RichTextLinkIdParsingFailed(ILogger logger, string dataItemId);

    [LoggerMessage(
        EventId = LogEventIds.InlineImageNotFound,
        Level = LogLevel.Debug,
        Message = "Inline image with asset ID '{AssetId}' not found in response images")]
    public static partial void InlineImageNotFound(ILogger logger, Guid assetId);

    [LoggerMessage(
        EventId = LogEventIds.ContentTypeFallbackToDynamic,
        Message = "Content type '{ContentTypeCodename}' has no mapped model, using DynamicElements")]
    public static partial void ContentTypeFallbackToDynamic(ILogger logger, LogLevel level, string contentTypeCodename);

    [LoggerMessage(
        EventId = LogEventIds.GenericQueryTypeFilterConflict,
        Level = LogLevel.Warning,
        Message = "Query uses generic model type '{TypeName}' (codename '{Codename}') and also specifies a system.type filter. Because filters are ANDed, this may narrow results unexpectedly.")]
    public static partial void GenericQueryTypeFilterConflict(ILogger logger, string typeName, string codename);

    [LoggerMessage(
        EventId = LogEventIds.GenericQueryTypeCodenameNotFound,
        Level = LogLevel.Warning,
        Message = "Query rejected: model '{TypeName}' has no resolvable content type codename. Ensure the type has [ContentTypeCodename] and the source generator is referenced, or register an ITypeProvider that maps it.")]
    public static partial void GenericQueryTypeCodenameNotFound(ILogger logger, string typeName);

    [LoggerMessage(
        EventId = LogEventIds.RichTextMaxDepthExceeded,
        Level = LogLevel.Warning,
        Message = "Rich text parsing exceeded maximum recursion depth ({MaxDepth}). Deeply nested content was truncated.")]
    public static partial void RichTextMaxDepthExceeded(ILogger logger, int maxDepth);

    [LoggerMessage(
        EventId = LogEventIds.PropertyDeserializationFailed,
        Level = LogLevel.Warning,
        Message = "Property '{ElementCodename}' deserialization failed for type '{TypeName}'")]
    public static partial void PropertyDeserializationFailed(
        ILogger logger, string elementCodename, string typeName, Exception exception);

    [LoggerMessage(
        EventId = LogEventIds.ElementMappingSkipped,
        Level = LogLevel.Debug,
        Message = "Element '{ElementCodename}' mapping skipped: envelope missing expected '{PropertyName}' property")]
    public static partial void ElementMappingSkipped(
        ILogger logger, string elementCodename, string propertyName);

    // ========== Pagination ==========

    [LoggerMessage(
        EventId = LogEventIds.PaginationStarted,
        Level = LogLevel.Debug,
        Message = "Starting {QueryType} pagination enumeration")]
    public static partial void PaginationStarted(ILogger logger, string queryType);

    [LoggerMessage(
        EventId = LogEventIds.PaginationCompleted,
        Level = LogLevel.Debug,
        Message = "Pagination completed for {QueryType}: {PageCount} pages, {TotalItems} items")]
    public static partial void PaginationCompleted(ILogger logger, string queryType, int pageCount, int totalItems);

}
