using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using QueryKit.Core;
using QueryKit.Core.Cache;
using QueryKit.Core.Queries;

namespace QueryKit.Core.Tests.Fixtures;

/// <summary>
/// Base fixture for query tests with automatic cleanup.
/// </summary>
public class QueryTestFixture : IDisposable
{
    private readonly List<IDisposable> _disposables = new();
    private readonly ICacheProvider _originalCacheProvider;
    private readonly ILoggerFactory _originalLoggerFactory;

    public QueryTestFixture()
    {
        // Store original configuration
        _originalCacheProvider = QueryKitConfiguration.Instance.CacheProvider;
        _originalLoggerFactory = QueryKitConfiguration.Instance.LoggerFactory;

        // Setup fresh cache for each test
        CacheProvider = new InMemoryCacheProvider();
        QueryKitConfiguration.Instance.CacheProvider = CacheProvider;

        // Use null logger by default (tests can override)
        QueryKitConfiguration.Instance.LoggerFactory = NullLoggerFactory.Instance;
    }

    public ICacheProvider CacheProvider { get; }

    /// <summary>
    /// Registers a disposable for automatic cleanup.
    /// </summary>
    public T Track<T>(T disposable) where T : IDisposable
    {
        _disposables.Add(disposable);
        return disposable;
    }

    /// <summary>
    /// Creates a query and tracks it for disposal.
    /// </summary>
    public LiveQuery<T> CreateQuery<T>(
        string cacheKey,
        Func<Task<T>> fetcher,
        CacheOptions? cacheOptions = null,
        RetryOptions? retryOptions = null)
    {
        var query = new LiveQuery<T>(cacheKey, fetcher, cacheOptions, retryOptions);
        return Track(query);
    }

    public void Dispose()
    {
        // Dispose all tracked resources
        foreach (var disposable in _disposables)
        {
            try
            {
                disposable?.Dispose();
            }
            catch
            {
                // Swallow disposal errors in tests
            }
        }

        // Restore original configuration
        QueryKitConfiguration.Instance.CacheProvider = _originalCacheProvider;
        QueryKitConfiguration.Instance.LoggerFactory = _originalLoggerFactory;

        // Dispose cache provider
        (CacheProvider as IDisposable)?.Dispose();
    }
}
