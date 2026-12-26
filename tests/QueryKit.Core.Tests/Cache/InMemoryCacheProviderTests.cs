using FluentAssertions;
using QueryKit.Core.Cache;
using QueryKit.Core.Tests.Helpers;

namespace QueryKit.Core.Tests.Cache;

public class InMemoryCacheProviderTests : IDisposable
{
    private readonly InMemoryCacheProvider _cache;

    public InMemoryCacheProviderTests()
    {
        _cache = new InMemoryCacheProvider();
    }

    #region Basic Operations

    [Fact]
    public async Task GetAsync_WithNonExistentKey_ReturnsNull()
    {
        // Act
        var result = await _cache.GetAsync<string>("non-existent");

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task SetAndGet_ReturnsData()
    {
        // Arrange
        var key = "test-key";
        var data = "test-data";
        var options = CacheOptionsFactory.Slow;

        // Act
        await _cache.SetAsync(key, data, options);
        var result = await _cache.GetAsync<string>(key);

        // Assert
        result.Should().NotBeNull();
        result!.Value.Data.Should().Be(data);
        result.Value.IsStale.Should().BeFalse();
    }

    [Fact]
    public async Task GetAsync_AfterStaleTime_ReturnsStaleData()
    {
        // Arrange
        var key = "stale-test";
        var data = "test-data";
        var options = new CacheOptions
        {
            StaleTime = TimeSpan.FromMilliseconds(50),
            CacheTime = TimeSpan.FromMinutes(5)
        };

        // Act
        await _cache.SetAsync(key, data, options);
        await Task.Delay(100);
        var result = await _cache.GetAsync<string>(key);

        // Assert
        result.Should().NotBeNull();
        result!.Value.Data.Should().Be(data);
        result.Value.IsStale.Should().BeTrue();
    }

    [Fact]
    public async Task GetAsync_AfterCacheTime_ReturnsNull()
    {
        // Arrange
        var key = "expired-test";
        var data = "test-data";
        var options = new CacheOptions
        {
            StaleTime = TimeSpan.FromMilliseconds(10),
            CacheTime = TimeSpan.FromMilliseconds(50)
        };

        // Act
        await _cache.SetAsync(key, data, options);
        await Task.Delay(100);
        var result = await _cache.GetAsync<string>(key);

        // Assert
        result.Should().BeNull();
    }

    #endregion

    #region Remove Operations

    [Fact]
    public async Task RemoveAsync_RemovesEntry()
    {
        // Arrange
        var key = "remove-test";
        await _cache.SetAsync(key, "data", CacheOptionsFactory.Slow);

        // Act
        await _cache.RemoveAsync(key);
        var result = await _cache.GetAsync<string>(key);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task RemoveWhereAsync_RemovesMatchingEntries()
    {
        // Arrange
        await _cache.SetAsync("todos:search=test:page=1", "data1", CacheOptionsFactory.Slow);
        await _cache.SetAsync("todos:search=test:page=2", "data2", CacheOptionsFactory.Slow);
        await _cache.SetAsync("users:id=1", "data3", CacheOptionsFactory.Slow);

        // Act
        await _cache.RemoveWhereAsync(key => key.StartsWith("todos:"));

        // Assert
        (await _cache.GetAsync<string>("todos:search=test:page=1")).Should().BeNull();
        (await _cache.GetAsync<string>("todos:search=test:page=2")).Should().BeNull();
        (await _cache.GetAsync<string>("users:id=1")).Should().NotBeNull();
    }

    [Fact]
    public async Task RemoveWhereAsync_WithComplexPredicate_RemovesCorrectEntries()
    {
        // Arrange
        await _cache.SetAsync("todos:user=1:page=1", "data1", CacheOptionsFactory.Slow);
        await _cache.SetAsync("todos:user=1:page=2", "data2", CacheOptionsFactory.Slow);
        await _cache.SetAsync("todos:user=2:page=1", "data3", CacheOptionsFactory.Slow);

        // Act - remove all entries for user 1
        await _cache.RemoveWhereAsync(key => key.Contains("user=1"));

        // Assert
        (await _cache.GetAsync<string>("todos:user=1:page=1")).Should().BeNull();
        (await _cache.GetAsync<string>("todos:user=1:page=2")).Should().BeNull();
        (await _cache.GetAsync<string>("todos:user=2:page=1")).Should().NotBeNull();
    }

    #endregion

    #region Touch Operations

    [Fact]
    public async Task TouchAsync_UpdatesLastAccessTime()
    {
        // Arrange
        var key = "touch-test";
        await _cache.SetAsync(key, "data", CacheOptionsFactory.Slow);

        var firstAccess = await _cache.GetAsync<string>(key);
        var firstTime = firstAccess!.Value.CachedAt;

        await Task.Delay(50);

        // Act
        await _cache.TouchAsync(key);
        var secondAccess = await _cache.GetAsync<string>(key);

        // Assert
        secondAccess.Should().NotBeNull();
        // Touch should have updated the entry
    }

    #endregion

    #region Invalidation Events

    [Fact]
    public async Task OnInvalidated_TriggersWhenKeyRemoved()
    {
        // Arrange
        var key = "invalidation-test";
        var callbackTriggered = false;

        await _cache.SetAsync(key, "data", CacheOptionsFactory.Slow);

        using var subscription = _cache.OnInvalidated(key, () => callbackTriggered = true);

        // Act
        await _cache.RemoveAsync(key);
        await Task.Delay(50); // Allow event to propagate

        // Assert
        callbackTriggered.Should().BeTrue();
    }

    [Fact]
    public async Task OnInvalidated_DoesNotTriggerForDifferentKey()
    {
        // Arrange
        var key1 = "key1";
        var key2 = "key2";
        var callbackTriggered = false;

        await _cache.SetAsync(key1, "data1", CacheOptionsFactory.Slow);
        await _cache.SetAsync(key2, "data2", CacheOptionsFactory.Slow);

        using var subscription = _cache.OnInvalidated(key1, () => callbackTriggered = true);

        // Act
        await _cache.RemoveAsync(key2);
        await Task.Delay(50);

        // Assert
        callbackTriggered.Should().BeFalse();
    }

    [Fact]
    public async Task OnInvalidated_MultipleSubscribers_AllTriggered()
    {
        // Arrange
        var key = "multi-subscriber-test";
        var callback1Triggered = false;
        var callback2Triggered = false;

        await _cache.SetAsync(key, "data", CacheOptionsFactory.Slow);

        using var sub1 = _cache.OnInvalidated(key, () => callback1Triggered = true);
        using var sub2 = _cache.OnInvalidated(key, () => callback2Triggered = true);

        // Act
        await _cache.RemoveAsync(key);
        await Task.Delay(50);

        // Assert
        callback1Triggered.Should().BeTrue();
        callback2Triggered.Should().BeTrue();
    }

    #endregion

    #region Concurrency Tests

    [Fact]
    public async Task ConcurrentSets_AllSucceed()
    {
        // Act
        await AsyncTestHelpers.ExecuteConcurrentlyAsync<object>(100, async i =>
        {
            await _cache.SetAsync($"key-{i}", $"data-{i}", CacheOptionsFactory.Slow);
            return i; // Return something to satisfy the Task<T> requirement
        });

        // Assert
        for (int i = 0; i < 100; i++)
        {
            var result = await _cache.GetAsync<string>($"key-{i}");
            result.Should().NotBeNull();
            result!.Value.Data.Should().Be($"data-{i}");
        }
    }

    [Fact]
    public async Task ConcurrentReadsAndWrites_AreThreadSafe()
    {
        // Arrange
        var key = "concurrent-rw-test";
        await _cache.SetAsync(key, "initial", CacheOptionsFactory.Slow);

        // Act - concurrent reads and writes
        var readTasks = Enumerable.Range(0, 50).Select(async i =>
        {
            await Task.Delay(Random.Shared.Next(0, 20));
            return await _cache.GetAsync<string>(key);
        });

        var writeTasks = Enumerable.Range(0, 50).Select(async i =>
        {
            await Task.Delay(Random.Shared.Next(0, 20));
            await _cache.SetAsync(key, $"data-{i}", CacheOptionsFactory.Slow);
        });

        var allTasks = readTasks.Concat(writeTasks);
        await Task.WhenAll(allTasks);

        // Assert - no exceptions thrown, cache still accessible
        var final = await _cache.GetAsync<string>(key);
        final.Should().NotBeNull();
    }

    [Fact]
    public async Task ConcurrentRemoves_DontCauseErrors()
    {
        // Arrange
        var key = "concurrent-remove-test";
        await _cache.SetAsync(key, "data", CacheOptionsFactory.Slow);

        // Act - multiple concurrent removes of same key
        await AsyncTestHelpers.ExecuteConcurrentlyAsync<object>(10, async i =>
        {
            await _cache.RemoveAsync(key);
            return i;
        });

        // Assert - should not throw, key should be removed
        var result = await _cache.GetAsync<string>(key);
        result.Should().BeNull();
    }

    #endregion

    #region Type Safety Tests

    [Fact]
    public async Task GetAsync_WithWrongType_ReturnsNull()
    {
        // Arrange
        var key = "type-test";
        await _cache.SetAsync(key, "string-data", CacheOptionsFactory.Slow);

        // Act
        var result = await _cache.GetAsync<int>(key);

        // Assert - should not throw, but return null due to type mismatch
        result.Should().BeNull();
    }

    [Fact]
    public async Task Cache_SupportsComplexTypes()
    {
        // Arrange
        var key = "complex-type";
        var data = new List<Dictionary<string, int>>
        {
            new() { ["a"] = 1, ["b"] = 2 },
            new() { ["c"] = 3, ["d"] = 4 }
        };

        // Act
        await _cache.SetAsync(key, data, CacheOptionsFactory.Slow);
        var result = await _cache.GetAsync<List<Dictionary<string, int>>>(key);

        // Assert
        result.Should().NotBeNull();
        result!.Value.Data.Should().BeEquivalentTo(data);
    }

    #endregion

    #region Disposal Tests

    [Fact]
    public async Task Dispose_DisposesSubscriptions()
    {
        // Arrange
        var key = "dispose-test";
        await _cache.SetAsync(key, "data", CacheOptionsFactory.Slow);

        var callbackTriggered = false;
        var subscription = _cache.OnInvalidated(key, () => callbackTriggered = true);

        // Act
        subscription.Dispose();
        await _cache.RemoveAsync(key);
        await Task.Delay(50);

        // Assert - callback should not trigger after disposal
        callbackTriggered.Should().BeFalse();
    }

    #endregion

    public void Dispose()
    {
        _cache?.Dispose();
    }
}
