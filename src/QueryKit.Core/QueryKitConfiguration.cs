using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using QueryKit.Core.Cache;
using QueryKit.Core.Queries;

namespace QueryKit.Core;

/// <summary>
/// Global configuration for QueryKit.
/// Configure once at application startup.
/// </summary>
public sealed class QueryKitConfiguration
{
    private static readonly Lazy<QueryKitConfiguration> _instance = new(() => new QueryKitConfiguration());
    private ICacheProvider _cacheProvider;
    private ILoggerFactory _loggerFactory;

    private QueryKitConfiguration()
    {
        _cacheProvider = new InMemoryCacheProvider();
        _loggerFactory = NullLoggerFactory.Instance;
        DefaultCacheOptions = CacheOptions.Default;
        DefaultRetryOptions = RetryOptions.Default;
    }

    /// <summary>
    /// Gets the global QueryKit configuration instance.
    /// </summary>
    public static QueryKitConfiguration Instance => _instance.Value;

    /// <summary>
    /// The cache provider to use (in-memory, Redis, etc.).
    /// </summary>
    public ICacheProvider CacheProvider
    {
        get => _cacheProvider;
        set => _cacheProvider = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// Logger factory for QueryKit components.
    /// </summary>
    public ILoggerFactory LoggerFactory
    {
        get => _loggerFactory;
        set => _loggerFactory = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// Default cache options for all queries (can be overridden per query).
    /// </summary>
    public CacheOptions DefaultCacheOptions { get; set; }

    /// <summary>
    /// Default retry options for all queries (can be overridden per query).
    /// </summary>
    public RetryOptions DefaultRetryOptions { get; set; }

    /// <summary>
    /// Configures QueryKit with custom settings.
    /// Call this at application startup before creating any queries.
    /// </summary>
    /// <example>
    /// <code>
    /// // In Program.cs or App.xaml.cs:
    /// QueryKitConfiguration.Configure(options =>
    /// {
    ///     options.CacheProvider = new RedisCacheProvider(redis);
    ///     options.LoggerFactory = serviceProvider.GetRequiredService&lt;ILoggerFactory&gt;();
    ///     options.DefaultCacheOptions = new CacheOptions 
    ///     { 
    ///         StaleTime = TimeSpan.FromMinutes(5) 
    ///     };
    /// });
    /// </code>
    /// </example>
    public static void Configure(Action<QueryKitConfiguration> configure)
    {
        configure?.Invoke(Instance);
    }
}
