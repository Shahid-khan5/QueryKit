using QueryKit.Core.Cache;
using QueryKit.Core.Queries;

namespace QueryKit.Core.Tests.Helpers;

/// <summary>
/// Builder pattern for creating test data with sensible defaults.
/// </summary>
public class TestDataBuilder
{
    public static int DefaultDelayMs { get; set; } = 10;
    
    public static async Task<string> CreateStringAsync(string value = "test-data")
    {
        await Task.Delay(DefaultDelayMs);
        return value;
    }
    
    public static async Task<int> CreateIntAsync(int value = 42)
    {
        await Task.Delay(DefaultDelayMs);
        return value;
    }
    
    public static async Task<List<T>> CreateListAsync<T>(params T[] items)
    {
        await Task.Delay(DefaultDelayMs);
        return new List<T>(items);
    }
    
    public static Func<Task<T>> CreateFetcher<T>(T value, int delayMs = 10, int? throwAfterCalls = null)
    {
        var callCount = 0;
        return async () =>
        {
            callCount++;
            if (throwAfterCalls.HasValue && callCount > throwAfterCalls.Value)
            {
                throw new InvalidOperationException("Intentional error after {throwAfterCalls.Value} calls");
            }
            await Task.Delay(delayMs);
            return value;
        };
    }
    
    public static Func<Task<T>> CreateCountingFetcher<T>(Func<int, T> valueFactory, int delayMs = 10)
    {
        var callCount = 0;
        return async () =>
        {
            await Task.Delay(delayMs);
            return valueFactory(++callCount);
        };
    }
    
    public static Func<Task<T>> CreateThrowingFetcher<T>(Exception exception)
    {
        return () => throw exception;
    }
}

/// <summary>
/// Factory for creating cache options with common configurations.
/// </summary>
public static class CacheOptionsFactory
{
    public static CacheOptions Fast => new()
    {
        StaleTime = TimeSpan.FromMilliseconds(50),
        CacheTime = TimeSpan.FromMilliseconds(200)
    };
    
    public static CacheOptions Slow => new()
    {
        StaleTime = TimeSpan.FromSeconds(10),
        CacheTime = TimeSpan.FromMinutes(5)
    };
    
    public static CacheOptions NoCache => new()
    {
        StaleTime = TimeSpan.Zero,
        CacheTime = TimeSpan.Zero
    };
    
    public static CacheOptions Custom(TimeSpan staleTime, TimeSpan cacheTime) => new()
    {
        StaleTime = staleTime,
        CacheTime = cacheTime
    };
}

/// <summary>
/// Factory for creating retry options with common configurations.
/// </summary>
public static class RetryOptionsFactory
{
    public static RetryOptions NoRetry => new()
    {
        MaxAttempts = 1,
        InitialDelay = TimeSpan.Zero
    };
    
    public static RetryOptions Fast => new()
    {
        MaxAttempts = 3,
        InitialDelay = TimeSpan.FromMilliseconds(10),
        MaxDelay = TimeSpan.FromMilliseconds(50),
        ExponentialBackoff = true
    };
    
    public static RetryOptions Standard => RetryOptions.Default;
}
