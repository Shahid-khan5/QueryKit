using FluentAssertions;
using QueryKit.Core.Queries;

namespace QueryKit.Core.Tests.Queries;

public class LiveQueryTests
{
    [Fact]
    public async Task Query_FirstFetch_SetsIsLoadingTrue()
    {
        // Arrange
        var query = new LiveQuery<string>(
            cacheKey: "test",
            fetcher: async () => 
            {
                await Task.Delay(50);
                return "data";
            }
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
        var query = new LiveQuery<string>(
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
        var query = new LiveQuery<string>(
            cacheKey: "error-test",
            fetcher: () => throw new InvalidOperationException("Test error")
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
        var fetchCount = 0;
        var query = new LiveQuery<string>(
            cacheKey: "invalidate-test",
            fetcher: async () => 
            {
                fetchCount++;
                await Task.Delay(10);
                return $"data-{fetchCount}";
            }
        );

        await query.FetchAsync();
        var firstData = query.Data;

        // Act
        await query.InvalidateAsync();

        // Assert
        fetchCount.Should().Be(2);
        query.Data.Should().NotBe(firstData);
    }
}
