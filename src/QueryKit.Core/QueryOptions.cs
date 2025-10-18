namespace QueryKit.Core;

/// <summary>
/// Configuration options for query behavior.
/// </summary>
public class QueryOptions
{
    /// <summary>
    /// Time after which cached data is considered stale and will be refetched.
    /// Default is 5 minutes.
    /// </summary>
    public TimeSpan StaleTime { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Time after which inactive queries will be garbage collected from cache.
    /// Renamed from CacheTime in TanStack Query v5.
    /// Default is 30 minutes.
    /// </summary>
    public TimeSpan GcTime { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Whether the query is enabled and should automatically fetch.
    /// Default is true.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Number of retry attempts on error.
    /// Default is 3.
    /// </summary>
    public int RetryCount { get; set; } = 3;

    /// <summary>
    /// Function to calculate retry delay based on attempt number.
    /// Default is exponential backoff: 2^attempt seconds.
    /// </summary>
    public Func<int, TimeSpan>? RetryDelay { get; set; }

    /// <summary>
    /// Predicate to determine if an error should trigger a retry.
    /// Default retries on network errors (HttpRequestException, TimeoutException).
    /// </summary>
    /// <remarks>
    /// First parameter is the retry attempt number (0-based).
    /// Second parameter is the exception that occurred.
    /// Returns true if the operation should be retried.
    /// </remarks>
    public Func<int, Exception, bool>? ShouldRetry { get; set; }

    /// <summary>
    /// Whether to refetch when the query is invalidated.
    /// Default is true.
    /// </summary>
    public bool RefetchOnInvalidate { get; set; } = true;

    /// <summary>
    /// Whether to keep previous data while fetching new data.
    /// Useful for pagination or search scenarios.
    /// Default is false.
    /// </summary>
    public bool KeepPreviousData { get; set; } = false;

    /// <summary>
    /// Callback invoked when the query successfully fetches data.
    /// </summary>
    public Action<object>? OnSuccess { get; set; }

    /// <summary>
    /// Callback invoked when the query encounters an error.
    /// </summary>
    public Action<Exception>? OnError { get; set; }

    /// <summary>
    /// Callback invoked when the query state changes (loading, error, success).
    /// </summary>
    public Action? OnStateChange { get; set; }
}
