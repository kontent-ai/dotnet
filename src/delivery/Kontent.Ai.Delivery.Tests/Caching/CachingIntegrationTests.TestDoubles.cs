using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Kontent.Ai.Delivery.Abstractions;
using Microsoft.Extensions.Logging;

namespace Kontent.Ai.Delivery.Tests.Caching;

public partial class CachingIntegrationTests
{
    private class TestCacheManager : IDeliveryCacheManager
    {
        public List<CachedItem> CachedItems { get; } = [];
        public Action? BeforeFill { get; set; }

        public async Task<CacheResult<T>?> GetOrSetAsync<T>(
            string cacheKey,
            Func<CancellationToken, Task<CacheEntry<T>?>> factory,
            TimeSpan? expiration = null,
            CancellationToken cancellationToken = default)
            where T : class
        {
            var existing = CachedItems.FirstOrDefault(i => i.Key == cacheKey);
            if (existing?.Value is T cached)
                return new CacheResult<T>(cached, existing.Dependencies);

            BeforeFill?.Invoke();
            var entry = await factory(cancellationToken);
            if (entry is null)
                return null;

            var deps = entry.Dependencies.ToList();
            CachedItems.Add(new CachedItem
            {
                Key = cacheKey,
                Value = entry.Value,
                Dependencies = deps
            });
            return new CacheResult<T>(entry.Value, deps) { FromFactory = true };
        }

        public Task<bool> InvalidateAsync(string[] dependencyKeys, CancellationToken cancellationToken = default)
            => Task.FromResult(true);

        public class CachedItem
        {
            public string Key { get; set; } = "";
            public object? Value { get; set; }
            public List<string> Dependencies { get; set; } = [];
        }
    }

    private sealed class CategoryCollectingLoggerProvider : ILoggerProvider
    {
        private readonly ConcurrentQueue<(string Category, LogLevel Level, string Message)> _entries = new();

        public IReadOnlyCollection<(string Category, LogLevel Level, string Message)> Entries => _entries.ToArray();

        public ILogger CreateLogger(string categoryName) => new CategoryCollectingLogger(categoryName, _entries);

        public void Dispose()
        {
        }

        private sealed class CategoryCollectingLogger(
            string categoryName,
            ConcurrentQueue<(string Category, LogLevel Level, string Message)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
                => entries.Enqueue((categoryName, logLevel, formatter(state, exception)));
        }
    }

    /// <summary>The outcome of one query, whatever its response type.</summary>
    private sealed record Read(bool IsCacheHit, ResponseSource Source, bool HasHeaders, string Content, string Dependencies);

    /// <summary>Serves every endpoint the cached queries use from the fixtures.</summary>
    private sealed class FixtureOrigin : HttpMessageHandler
    {
        private readonly TaskCompletionSource _firstRequest = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _requestCount;

        /// <summary>No request is answered before this completes.</summary>
        public Task Answer { get; set; } = Task.CompletedTask;

        public HttpStatusCode? Failure { get; set; }

        public int RequestCount => Volatile.Read(ref _requestCount);

        public bool WaitRequested { get; private set; }

        public Task FirstRequest => _firstRequest.Task;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _requestCount);
            WaitRequested = request.Headers.Contains("X-KC-Wait-For-Loading-New-Content");
            _firstRequest.TrySetResult();
            await Answer.WaitAsync(cancellationToken);

            var path = string.Concat(request.RequestUri!.Segments[2..]);
            var body = Failure is null
                ? await ReadFixtureAsync($"DeliveryClient/{FixtureOf(path)}.json")
                : """{"message":"Server error","error_code":500}""";
            return new HttpResponseMessage(Failure ?? HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        }

        private static string FixtureOf(string path) => path switch
        {
            $"items/{ItemCodename}" => ItemCodename,
            "items" => "articles",
            "types/article" => "article",
            "types" => "types_accessory",
            "taxonomies/personas" => "taxonomies_personas",
            "taxonomies" => "taxonomies_multiple",
            _ => throw new ArgumentOutOfRangeException(nameof(path), path, "No fixture for this path."),
        };
    }
}
