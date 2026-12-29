namespace Kontent.Ai.Delivery.Logging;

/// <summary>
/// Centralized Event ID constants for structured logging.
/// Each range is reserved for a specific area of the SDK.
/// </summary>
internal static class LogEventIds
{
    // ========== Query Execution (1000-1099) ==========

    /// <summary>Query execution completed successfully.</summary>
    public const int QueryCompleted = 1001;

    /// <summary>Query execution failed.</summary>
    public const int QueryFailed = 1002;

    /// <summary>Response contains stale content.</summary>
    public const int QueryStaleContent = 1040;

    // ========== Cache Operations (1100-1199) ==========

    /// <summary>Cache invalidation started.</summary>
    public const int CacheInvalidateStarting = 1120;

    /// <summary>Cache invalidation completed.</summary>
    public const int CacheInvalidateCompleted = 1121;

    /// <summary>Failed to parse structured error from API response.</summary>
    public const int ApiErrorParsingFailed = 1142;

    /// <summary>Cache invalidation operation failed.</summary>
    public const int CacheInvalidationFailed = 1143;

    /// <summary>Cache invalidation cleared the memory tier but did not reach the distributed tier or backplane.</summary>
    public const int CacheInvalidationNotDistributed = 1145;

    /// <summary>Failed to parse modular content from cached JSON payload.</summary>
    public const int CacheModularContentParseFailed = 1144;

    /// <summary>Cache purge operation failed.</summary>
    public const int CachePurgeFailed = 1146;

    /// <summary>Cache purge cleared the memory tier but did not reach the distributed tier or backplane.</summary>
    public const int CachePurgeNotDistributed = 1147;

    // ========== Content Mapping (1400-1499) ==========

    /// <summary>Linked item not found in modular_content (possibly due to depth limit).</summary>
    public const int LinkedItemNotFound = 1400;

    /// <summary>Embedded content item not found in modular_content (possibly due to depth limit).</summary>
    public const int EmbeddedContentNotFound = 1401;

    /// <summary>Rich text HTML parsing failed.</summary>
    public const int RichTextParsingFailed = 1403;

    /// <summary>Embedded content element missing required codename attribute.</summary>
    public const int EmbeddedContentMissingCodename = 1404;

    /// <summary>Rich text link item ID could not be parsed as GUID.</summary>
    public const int RichTextLinkIdParsingFailed = 1406;

    /// <summary>Inline image asset not found in response.</summary>
    public const int InlineImageNotFound = 1407;

    /// <summary>Content type has no mapped model, falling back to dynamic.</summary>
    public const int ContentTypeFallbackToDynamic = 1408;

    /// <summary>Generic query has conflicting system.type filter from user.</summary>
    public const int GenericQueryTypeFilterConflict = 1409;

    /// <summary>Generic query could not resolve content type codename from type provider.</summary>
    public const int GenericQueryTypeCodenameNotFound = 1410;

    /// <summary>Rich text parsing exceeded maximum recursion depth.</summary>
    public const int RichTextMaxDepthExceeded = 1411;

    /// <summary>Property deserialization failed during element mapping.</summary>
    public const int PropertyDeserializationFailed = 1412;

    /// <summary>Element mapping skipped due to missing envelope property.</summary>
    public const int ElementMappingSkipped = 1413;
}
