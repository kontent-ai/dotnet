using System.Diagnostics;
using System.Net;
using Kontent.Ai.Delivery.Logging;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Api.QueryBuilders.Helpers;

/// <summary>
/// Eliminates logging boilerplate across query builders by capturing
/// the two parameters that vary (queryType, identifier).
/// </summary>
internal sealed class QueryLoggingHelper(ILogger? logger, string queryType, string identifier)
{
    public void LogQueryStarting()
    {
        if (logger is not null)
            LoggerMessages.QueryStarting(logger, queryType, identifier);
    }

    public void LogQueryFailed(long startTimestamp, HttpStatusCode statusCode, IError? error)
    {
        if (logger is null)
            return;

        var level = IsMissingContent(statusCode, error) ? LogLevel.Information : LogLevel.Error;
        var elapsedMs = ElapsedMs(startTimestamp);
        LoggerMessages.QueryFailed(logger, level, queryType, identifier, elapsedMs, statusCode, error?.Message, exception: null);
    }

    public void LogQueryCompleted(long startTimestamp, HttpStatusCode statusCode, bool cacheHit, bool hasStaleContent = false)
    {
        if (logger is null)
            return;
        if (hasStaleContent)
            LoggerMessages.QueryStaleContent(logger, identifier);
        var elapsedMs = ElapsedMs(startTimestamp);
        LoggerMessages.QueryCompleted(logger, queryType, identifier, elapsedMs, statusCode, cacheHit);
    }

    // The API's codes for an item or asset (100), type (101), element (102) or taxonomy group (104) that is not there,
    // which an application expects in normal operation. Its other 404s (unknown environment, archived project,
    // unroutable request) and a 404 without the API's envelope, a proxy's for example, are faults.
    private static bool IsMissingContent(HttpStatusCode statusCode, IError? error) =>
        statusCode is HttpStatusCode.NotFound && error?.ErrorCode is 100 or 101 or 102 or 104;

    private static long ElapsedMs(long startTimestamp) => (long)Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
}
