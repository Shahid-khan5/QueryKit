namespace QueryKit.Core;

/// <summary>
/// Configuration options for the QueryClient.
/// </summary>
public class QueryClientOptions
{
    /// <summary>
    /// Default options applied to all queries unless overridden.
    /// </summary>
    public QueryOptions DefaultQueryOptions { get; set; } = new();
}

/// <summary>
/// Options for controlling query invalidation behavior.
/// </summary>
public class InvalidateOptions
{
    /// <summary>
    /// Determines which queries should be refetched after invalidation.
    /// </summary>
    /// <remarks>
    /// Default is <see cref="RefetchType.Active"/> - only active queries refetch.
    /// </remarks>
    public RefetchType RefetchType { get; set; } = RefetchType.Active;

    /// <summary>
    /// Whether to throw errors encountered during refetch.
    /// </summary>
    /// <remarks>
    /// Default is false - errors are swallowed.
    /// </remarks>
    public bool ThrowOnError { get; set; } = false;

    /// <summary>
    /// Whether to cancel any ongoing fetches before refetching.
    /// </summary>
    /// <remarks>
    /// Default is true - ongoing fetches are cancelled.
    /// </remarks>
    public bool CancelRefetch { get; set; } = true;
}

/// <summary>
/// Options for controlling query cancellation behavior.
/// </summary>
public class CancelOptions
{
    /// <summary>
    /// Whether to cancel silently without notifying subscribers.
    /// </summary>
    /// <remarks>
    /// Default is false - subscribers are notified of cancellation.
    /// </remarks>
    public bool Silent { get; set; } = false;
}

/// <summary>
/// Options for controlling query refetch behavior.
/// </summary>
public class RefetchOptions
{
    /// <summary>
    /// Whether to throw errors encountered during refetch.
    /// </summary>
    /// <remarks>
    /// Default is false - errors are swallowed.
    /// </remarks>
    public bool ThrowOnError { get; set; } = false;

    /// <summary>
    /// Whether to cancel any ongoing fetches before refetching.
    /// </summary>
    /// <remarks>
    /// Default is true - ongoing fetches are cancelled.
    /// </remarks>
    public bool CancelRefetch { get; set; } = true;
}
