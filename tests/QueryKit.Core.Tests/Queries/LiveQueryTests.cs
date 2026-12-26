using FluentAssertions;
using QueryKit.Core.Cache;
using QueryKit.Core.Queries;
using QueryKit.Core.Tests.Fixtures;
using QueryKit.Core.Tests.Helpers;

namespace QueryKit.Core.Tests.Queries;

public class LiveQueryTests : IClassFixture<QueryTestFixture>
{
    private readonly QueryTestFixture _fixture;

    public LiveQueryTests(QueryTestFixture fixture)
    {
        _fixture = fixture;
    }

    #region Basic Functionality Tests

    [Fact]
    public async Task Query_FirstFetch_SetsIsLoadingTrue()
    {
        // Arrange
        var query = _fixture.CreateQuery(
            cacheKey: "test",
            fetcher: TestDataBuilder.CreateFetcher("data", delayMs: 50)
        );

        // Act
        var fetchTask = query.FetchAsync();

        // Assert (during fetch)
        query.IsLoading.Should().BeTrue();
        query.IsFetching.Should().BeTrue();

        await fetchTask;

        // Assert (after fetch)
        query.IsLoading.Should().BeFalse();
        query.IsFetching.Should().BeFalse();
        query.IsSuccess.Should().BeTrue();
        query.Data.Should().Be("data");
    }

    [Fact]
    public async Task Query_WithCache_ReturnsImmediately()
    {
        // Arrange
        var fetchCount = 0;
        var query = _fixture.CreateQuery(
            cacheKey: "cached-test",
            fetcher: async () =>
            {
                fetchCount++;
                await Task.Delay(10);
                return "data";
            }
        );

        // Act
        await query.FetchAsync();
        await query.FetchAsync(); // Second fetch should use cache

        // Assert
        fetchCount.Should().Be(1);
        query.Data.Should().Be("data");
    }

    [Fact]
    public async Task Query_OnError_SetsErrorState()
    {
        // Arrange
        var query = _fixture.CreateQuery(
            cacheKey: "error-test",
            fetcher: TestDataBuilder.CreateThrowingFetcher<string>(
                new InvalidOperationException("Test error")
            )
        );

        // Act
        await query.FetchAsync();

        // Assert
        query.IsError.Should().BeTrue();
        query.IsSuccess.Should().BeFalse();
        query.Error.Should().NotBeNull();
        query.Error.Should().BeOfType<InvalidOperationException>();
    }

    [Fact]
    public async Task Query_Invalidate_RefetchesData()
    {
        // Arrange
        var query = _fixture.CreateQuery(
            cacheKey: "invalidate-test",
            fetcher: TestDataBuilder.CreateCountingFetcher<string>(count => $"data-{count}")
        );

        await query.FetchAsync();
        var firstData = query.Data;

        // Act
        await query.InvalidateAsync();

        // Assert
        query.Data.Should().NotBe(firstData);
        query.Data.Should().Be("data-2");
    }

    #endregion

    #region State Management Tests

    [Fact]
    public async Task Query_InitialState_IsCorrect()
    {
        // Arrange & Act
        var query = _fixture.CreateQuery(
            cacheKey: "initial-state",
            fetcher: TestDataBuilder.CreateFetcher("data")
        );

        // Assert
        query.Data.Should().BeNull();
        query.Error.Should().BeNull();
        query.IsLoading.Should().BeFalse();
        query.IsFetching.Should().BeFalse();
        query.IsSuccess.Should().BeFalse();
        query.IsError.Should().BeFalse();
        query.IsStale.Should().BeFalse();
    }

    [Fact]
    public async Task Query_AfterSuccessfulFetch_HasCorrectState()
    {
        // Arrange
        var query = _fixture.CreateQuery(
            cacheKey: "success-state",
            fetcher: TestDataBuilder.CreateFetcher("success-data")
        );

        // Act
        await query.FetchAsync();

        // Assert
        query.Data.Should().Be("success-data");
        query.Error.Should().BeNull();
        query.IsLoading.Should().BeFalse();
        query.IsFetching.Should().BeFalse();
        query.IsSuccess.Should().BeTrue();
        query.IsError.Should().BeFalse();
        query.IsStale.Should().BeFalse();
    }

    [Fact]
    public async Task Query_AfterError_KeepsOldDataIfExists()
    {
        // Arrange
        var shouldThrow = false;
        var query = _fixture.CreateQuery(
            cacheKey: "error-keeps-data",
            fetcher: async () =>
            {
                await Task.Delay(10);
                if (shouldThrow)
                    throw new InvalidOperationException("Test error");
                return "original-data";
            }
        );

        await query.FetchAsync();
        var originalData = query.Data;

        // Act - make second fetch fail
        shouldThrow = true;
        await query.RefetchAsync();

        // Assert - should keep old data even after error
        query.Data.Should().Be(originalData);
        query.IsError.Should().BeTrue();
        query.IsSuccess.Should().BeTrue(); // Still success because we have data
    }

    #endregion

    #region Concurrency Tests

    [Fact]
    public async Task Query_ConcurrentFetches_OnlyFetchesOnce()
    {
        // Arrange
        var fetchCount = 0;
        var query = _fixture.CreateQuery(
            cacheKey: "concurrent-test",
            fetcher: async () =>
            {
                Interlocked.Increment(ref fetchCount);
                await Task.Delay(100);
                return "data";
            }
        );

        // Act - start 10 concurrent fetches
        var tasks = Enumerable.Range(0, 10)
            .Select(_ => query.FetchAsync())
            .ToArray();

        await Task.WhenAll(tasks);

        // Assert - should only fetch once despite concurrent requests
        fetchCount.Should().Be(1);
        query.Data.Should().Be("data");
    }

    [Fact]
    public async Task Query_ParallelQueries_AreIndependent()
    {
        // Arrange & Act
        var results = await AsyncTestHelpers.ExecuteConcurrentlyAsync(5, async i =>
        {
            var query = _fixture.CreateQuery(
                cacheKey: $"parallel-{i}",
                fetcher: TestDataBuilder.CreateFetcher($"data-{i}")
            );
            await query.FetchAsync();
            return query.Data;
        });

        // Assert
        results.Should().HaveCount(5);
        results.Should().OnlyHaveUniqueItems();
        for (int i = 0; i < 5; i++)
        {
            results[i].Should().Be($"data-{i}");
        }
    }

    #endregion

    #region Cache Behavior Tests

    [Fact]
    public async Task Query_WithStaleCache_RefetchesInBackground()
    {
        // Arrange
        var fetchCount = 0;
        var query = _fixture.CreateQuery(
            cacheKey: "stale-test",
            fetcher: TestDataBuilder.CreateCountingFetcher<string>(count =>
            {
                fetchCount = count;
                return $"data-{count}";
            }),
            cacheOptions: new CacheOptions
            {
                StaleTime = TimeSpan.FromMilliseconds(50),
                CacheTime = TimeSpan.FromMinutes(5)
            }
        );

        // Initial fetch
        await query.FetchAsync();
        query.Data.Should().Be("data-1");

        // Wait for data to become stale
        await Task.Delay(100);

        // Act - fetch again should return stale data immediately then refetch
        var fetchTask = query.FetchAsync();
        query.Data.Should().Be("data-1"); // Immediate stale data

        await fetchTask;

        // Assert - should have refetched
        fetchCount.Should().Be(2);
        query.Data.Should().Be("data-2");
    }

    [Fact]
    public async Task Query_WithExpiredCache_FetchesImmediately()
    {
        // Arrange
        var fetchCount = 0;
        var query = _fixture.CreateQuery(
            cacheKey: "expired-test",
            fetcher: TestDataBuilder.CreateCountingFetcher<string>(count =>
            {
                fetchCount = count;
                return $"data-{count}";
            }),
            cacheOptions: new CacheOptions
            {
                StaleTime = TimeSpan.FromMilliseconds(50),
                CacheTime = TimeSpan.FromMilliseconds(100)
            }
        );

        // Initial fetch
        await query.FetchAsync();
        query.Data.Should().Be("data-1");

        // Wait for cache to expire
        await Task.Delay(150);

        // Act - should fetch fresh data
        await query.FetchAsync();

        // Assert
        fetchCount.Should().Be(2);
        query.Data.Should().Be("data-2");
    }

    #endregion

    #region Property Change Notification Tests

    [Fact]
    public async Task Query_PropertyChanges_RaiseNotifications()
    {
        // Arrange
        var query = _fixture.CreateQuery(
            cacheKey: "property-change-test",
            fetcher: TestDataBuilder.CreateFetcher("data", delayMs: 50)
        );

        using var tracker = new PropertyChangeTracker(query);

        // Act
        await query.FetchAsync();

        // Assert
        tracker.WasChanged(nameof(query.IsLoading)).Should().BeTrue();
        tracker.WasChanged(nameof(query.IsFetching)).Should().BeTrue();
        tracker.WasChanged(nameof(query.Data)).Should().BeTrue();
        tracker.WasChanged(nameof(query.IsSuccess)).Should().BeTrue();
    }

    [Fact]
    public async Task Query_OnError_RaisesErrorPropertyChanges()
    {
        // Arrange
        var query = _fixture.CreateQuery(
            cacheKey: "error-property-test",
            fetcher: TestDataBuilder.CreateThrowingFetcher<string>(
                new InvalidOperationException("Test")
            )
        );

        using var tracker = new PropertyChangeTracker(query);

        // Act
        await query.FetchAsync();

        // Assert
        tracker.WasChanged(nameof(query.Error)).Should().BeTrue();
        tracker.WasChanged(nameof(query.IsError)).Should().BeTrue();
    }

    #endregion

    #region Retry Logic Tests

    [Fact]
    public async Task Query_WithRetry_RetriesOnFailure()
    {
        // Arrange
        var attemptCount = 0;
        var query = _fixture.CreateQuery(
            cacheKey: "retry-test",
            fetcher: async () =>
            {
                attemptCount++;
                await Task.Delay(10);
                if (attemptCount < 3)
                    throw new InvalidOperationException($"Attempt {attemptCount}");
                return "success";
            },
            retryOptions: RetryOptionsFactory.Fast
        );

        // Act
        await query.FetchAsync();

        // Assert
        attemptCount.Should().Be(3);
        query.Data.Should().Be("success");
        query.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Query_WithRetryExhausted_SetsErrorState()
    {
        // Arrange
        var attemptCount = 0;
        var query = _fixture.CreateQuery<int>(
            cacheKey: "retry-exhausted-test",
            fetcher: async () =>
            {
                attemptCount++;
                await Task.Delay(10);
                throw new InvalidOperationException($"Attempt {attemptCount}");
            },
            retryOptions: RetryOptionsFactory.Fast
        );

        // Act
        await query.FetchAsync();

        // Assert
        attemptCount.Should().BeGreaterThan(1);
        query.IsError.Should().BeTrue();
        query.Error.Should().BeOfType<InvalidOperationException>();
    }

    #endregion

    #region Disposal Tests

    [Fact]
    public async Task Query_AfterDisposal_DoesNotFetch()
    {
        // Arrange
        var fetchCount = 0;
        var query = new LiveQuery<string>(
            cacheKey: "disposal-test",
            fetcher: async () =>
            {
                fetchCount++;
                await Task.Delay(10);
                return "data";
            }
        );

        // Act
        query.Dispose();
        await query.FetchAsync();

        // Assert - should not fetch after disposal
        fetchCount.Should().Be(0);
    }

    [Fact]
    public void Query_Dispose_IsIdempotent()
    {
        // Arrange
        var query = _fixture.CreateQuery(
            cacheKey: "dispose-idempotent",
            fetcher: TestDataBuilder.CreateFetcher("data")
        );

        // Act & Assert - should not throw
        query.Dispose();
        query.Dispose();
        query.Dispose();
    }

    #endregion

    #region Refetch Tests

    [Fact]
    public async Task Query_Refetch_ForcesNewFetch()
    {
        // Arrange
        var fetchCount = 0;
        var query = _fixture.CreateQuery(
            cacheKey: "refetch-test",
            fetcher: TestDataBuilder.CreateCountingFetcher<string>(count =>
            {
                fetchCount = count;
                return $"data-{count}";
            })
        );

        await query.FetchAsync();

        // Act
        await query.RefetchAsync();

        // Assert
        fetchCount.Should().Be(2);
        query.Data.Should().Be("data-2");
    }

    #endregion
}
