namespace QueryKit.Core.Queries;

/// <summary>
/// Retry configuration for failed query executions.
/// </summary>
public sealed class RetryOptions
{
    /// <summary>
    /// Maximum number of retry attempts. Default: 3.
    /// </summary>
    public int MaxAttempts { get; init; } = 3;

    /// <summary>
    /// Initial delay before the first retry. Default: 1 second.
    /// </summary>
    public TimeSpan InitialDelay { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Maximum delay between retries. Default: 30 seconds.
    /// </summary>
    public TimeSpan MaxDelay { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Whether to use exponential backoff (delay doubles each attempt). Default: true.
    /// </summary>
    public bool ExponentialBackoff { get; init; } = true;

    /// <summary>
    /// Default retry options.
    /// </summary>
    public static RetryOptions Default { get; } = new();
}
