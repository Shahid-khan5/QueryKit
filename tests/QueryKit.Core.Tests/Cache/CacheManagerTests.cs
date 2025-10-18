using FluentAssertions;
using QueryKit.Core.Cache;

namespace QueryKit.Core.Tests.Cache;

public class CacheManagerTests
{
    private readonly CacheManager _cache;

    public CacheManagerTests()
    {
        _cache = CacheManager.Instance;
        _cache.Clear();
    }

    [Fact]
    public void Get_WithNonExistentKey_ReturnsNull()
    {
        // Act
        var result = _cache.Get<string>("non-existent");

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void Set_And_Get_ReturnsData()
    {
        // Arrange
        var key = "test-key";
        var data = "test-data";
        var options = new CacheOptions { StaleTime = TimeSpan.FromMinutes(1) };

        // Act
        _cache.Set(key, data, options);
        var result = _cache.Get<string>(key);

        // Assert
        result.Should().NotBeNull();
        result!.Value.Data.Should().Be(data);
        result.Value.IsStale.Should().BeFalse();
    }

    [Fact]
    public async Task Get_AfterStaleTime_ReturnsStaleData()
    {
        // Arrange
        var key = "stale-test";
        var data = "test-data";
        var options = new CacheOptions { StaleTime = TimeSpan.FromMilliseconds(50) };

        // Act
        _cache.Set(key, data, options);
        await Task.Delay(100);
        var result = _cache.Get<string>(key);

        // Assert
        result.Should().NotBeNull();
        result!.Value.Data.Should().Be(data);
        result.Value.IsStale.Should().BeTrue();
    }

    [Fact]
    public async Task Get_AfterCacheTime_ReturnsNull()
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
        _cache.Set(key, data, options);
        await Task.Delay(100);
        var result = _cache.Get<string>(key);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void Update_ExistingEntry_ModifiesData()
    {
        // Arrange
        var key = "update-test";
        var initialData = new List<int> { 1, 2, 3 };
        var options = CacheOptions.Default;

        _cache.Set(key, initialData, options);

        // Act
        var updated = _cache.Update<List<int>>(key, list => list.Append(4).ToList());

        // Assert
        updated.Should().BeTrue();
        var result = _cache.Get<List<int>>(key);
        result!.Value.Data.Should().BeEquivalentTo(new[] { 1, 2, 3, 4 });
    }

    [Fact]
    public void Update_NonExistentEntry_ReturnsFalse()
    {
        // Act
        var updated = _cache.Update<string>("non-existent", s => s + "updated");

        // Assert
        updated.Should().BeFalse();
    }

    [Fact]
    public void Invalidate_RemovesEntry()
    {
        // Arrange
        var key = "invalidate-test";
        _cache.Set(key, "data", CacheOptions.Default);

        // Act
        _cache.Invalidate(key);
        var result = _cache.Get<string>(key);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void InvalidateWhere_RemovesMatchingEntries()
    {
        // Arrange
        _cache.Set("todos:search=test:page=1", "data1", CacheOptions.Default);
        _cache.Set("todos:search=test:page=2", "data2", CacheOptions.Default);
        _cache.Set("users:id=1", "data3", CacheOptions.Default);

        // Act
        _cache.InvalidateWhere(key => key.StartsWith("todos:"));

        // Assert
        _cache.Get<string>("todos:search=test:page=1").Should().BeNull();
        _cache.Get<string>("todos:search=test:page=2").Should().BeNull();
        _cache.Get<string>("users:id=1").Should().NotBeNull();
    }

    [Fact]
    public void InvalidatePrefix_RemovesEntriesWithPrefix()
    {
        // Arrange
        _cache.Set("todos:1", "data1", CacheOptions.Default);
        _cache.Set("todos:2", "data2", CacheOptions.Default);
        _cache.Set("users:1", "data3", CacheOptions.Default);

        // Act
        _cache.InvalidatePrefix("todos:");

        // Assert
        _cache.Get<string>("todos:1").Should().BeNull();
        _cache.Get<string>("todos:2").Should().BeNull();
        _cache.Get<string>("users:1").Should().NotBeNull();
    }

    [Fact]
    public void Clear_RemovesAllEntries()
    {
        // Arrange
        _cache.Set("key1", "data1", CacheOptions.Default);
        _cache.Set("key2", "data2", CacheOptions.Default);

        // Act
        _cache.Clear();

        // Assert
        _cache.Get<string>("key1").Should().BeNull();
        _cache.Get<string>("key2").Should().BeNull();
    }

    [Fact]
    public void OnInvalidated_TriggersCallback()
    {
        // Arrange
        var key = "callback-test";
        var callbackTriggered = false;

        _cache.Set(key, "data", CacheOptions.Default);
        _cache.OnInvalidated(key, () => callbackTriggered = true);

        // Act
        _cache.Invalidate(key);

        // Assert
        callbackTriggered.Should().BeTrue();
    }
}
