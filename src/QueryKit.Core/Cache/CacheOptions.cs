namespace QueryKit.Core.Cache;

/// <summary>
/// Configuration options for query caching behavior.
/// </summary>
public sealed class CacheOptions
{
    /// <summary>
    /// Time before data is considered stale and eligible for background refresh.
    /// During this period, cached data is returned immediately without refetching.
    /// Default: 0 (always stale).
    /// </summary>
    public TimeSpan StaleTime { get; init; } = TimeSpan.Zero;

    /// <summary>
    /// Time before cache entry is garbage collected.
    /// After this period, data must be refetched completely.
    /// Default: 5 minutes.
    /// </summary>
    public TimeSpan CacheTime { get; init; } = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Default cache options with standard settings.
    /// </summary>
    public static CacheOptions Default { get; } = new();
}
