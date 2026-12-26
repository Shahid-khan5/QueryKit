namespace QueryKit.Core.Tests.Helpers;

/// <summary>
/// Utilities for testing async operations.
/// </summary>
public static class AsyncTestHelpers
{
    /// <summary>
    /// Waits for a condition to be true with timeout.
    /// </summary>
    public static async Task<bool> WaitForConditionAsync(
        Func<bool> condition, 
        TimeSpan timeout, 
        TimeSpan? pollInterval = null)
    {
        var interval = pollInterval ?? TimeSpan.FromMilliseconds(10);
        var endTime = DateTime.UtcNow + timeout;

        while (DateTime.UtcNow < endTime)
        {
            if (condition())
                return true;

            await Task.Delay(interval);
        }

        return condition();
    }

    /// <summary>
    /// Waits for a property to have a specific value.
    /// </summary>
    public static async Task<bool> WaitForPropertyAsync<T>(
        Func<T> getter,
        T expectedValue,
        TimeSpan timeout,
        IEqualityComparer<T>? comparer = null)
    {
        comparer ??= EqualityComparer<T>.Default;
        return await WaitForConditionAsync(
            () => comparer.Equals(getter(), expectedValue),
            timeout
        );
    }

    /// <summary>
    /// Executes multiple tasks concurrently and waits for all.
    /// </summary>
    public static async Task<T[]> ExecuteConcurrentlyAsync<T>(int count, Func<int, Task<T>> factory)
    {
        var tasks = Enumerable.Range(0, count).Select(factory).ToArray();
        return await Task.WhenAll(tasks);
    }

    /// <summary>
    /// Creates a cancellation token that cancels after a delay.
    /// </summary>
    public static CancellationToken CreateTimeoutToken(TimeSpan timeout)
    {
        var cts = new CancellationTokenSource();
        cts.CancelAfter(timeout);
        return cts.Token;
    }
}

/// <summary>
/// Helper for measuring execution time.
/// </summary>
public class ExecutionTimer : IDisposable
{
    private readonly System.Diagnostics.Stopwatch _stopwatch;
    private readonly Action<TimeSpan>? _onComplete;

    public ExecutionTimer(Action<TimeSpan>? onComplete = null)
    {
        _onComplete = onComplete;
        _stopwatch = System.Diagnostics.Stopwatch.StartNew();
    }

    public TimeSpan Elapsed => _stopwatch.Elapsed;

    public void Dispose()
    {
        _stopwatch.Stop();
        _onComplete?.Invoke(_stopwatch.Elapsed);
    }
}
