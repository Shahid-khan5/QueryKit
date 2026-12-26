using FluentAssertions;
using QueryKit.Core.Mutations;
using QueryKit.Core.Tests.Fixtures;
using QueryKit.Core.Tests.Helpers;

namespace QueryKit.Core.Tests.Mutations;

public class MutationTests : IClassFixture<QueryTestFixture>
{
    private readonly QueryTestFixture _fixture;

    public MutationTests(QueryTestFixture fixture)
    {
        _fixture = fixture;
    }

    #region Basic Functionality Tests

    [Fact]
    public async Task Mutation_Success_UpdatesState()
    {
        // Arrange
        var mutation = _fixture.Track(new Mutation<string, int>(
            mutationFn: async (id) =>
            {
                await Task.Delay(10);
                return $"Result: {id}";
            }
        ));

        // Act
        var result = await mutation.ExecuteAsync(42);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be("Result: 42");
        mutation.IsSuccess.Should().BeTrue();
        mutation.Data.Should().Be("Result: 42");
        mutation.IsLoading.Should().BeFalse();
        mutation.Variables.Should().Be(42);
    }

    [Fact]
    public async Task Mutation_Error_SetsErrorState()
    {
        // Arrange
        var mutation = _fixture.Track(new Mutation<string, int>(
            mutationFn: (id) => throw new InvalidOperationException("Test error")
        ));

        // Act
        var result = await mutation.ExecuteAsync(42);

        // Assert
        result.IsError.Should().BeTrue();
        mutation.IsError.Should().BeTrue();
        mutation.Error.Should().BeOfType<InvalidOperationException>();
        mutation.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Mutation_Reset_ClearsState()
    {
        // Arrange
        var mutation = _fixture.Track(new Mutation<string, int>(
            mutationFn: async (id) => "data"
        ));

        await mutation.ExecuteAsync(1);

        // Act
        mutation.Reset();

        // Assert
        mutation.IsIdle.Should().BeTrue();
        mutation.IsSuccess.Should().BeFalse();
        mutation.Data.Should().BeNull();
        mutation.Error.Should().BeNull();
    }

    #endregion

    #region State Management Tests

    [Fact]
    public void Mutation_InitialState_IsIdle()
    {
        // Arrange & Act
        var mutation = _fixture.Track(new Mutation<string, int>(
            mutationFn: async (id) => "data"
        ));

        // Assert
        mutation.IsIdle.Should().BeTrue();
        mutation.IsLoading.Should().BeFalse();
        mutation.IsSuccess.Should().BeFalse();
        mutation.IsError.Should().BeFalse();
        mutation.Data.Should().BeNull();
        mutation.Error.Should().BeNull();
        mutation.Variables.Should().Be(default(int));
    }

    [Fact]
    public async Task Mutation_DuringExecution_IsLoading()
    {
        // Arrange
        var tcs = new TaskCompletionSource<string>();
        var mutation = _fixture.Track(new Mutation<string, int>(
            mutationFn: async (id) => await tcs.Task
        ));

        // Act
        var executeTask = mutation.ExecuteAsync(42);

        // Assert (during execution)
        await AsyncTestHelpers.WaitForConditionAsync(
            () => mutation.IsLoading,
            TimeSpan.FromSeconds(1)
        );

        mutation.IsLoading.Should().BeTrue();
        mutation.IsIdle.Should().BeFalse();
        mutation.CanExecute.Should().BeFalse();

        // Complete
        tcs.SetResult("done");
        await executeTask;
    }

    [Fact]
    public async Task Mutation_AfterSuccess_HasCorrectState()
    {
        // Arrange
        var mutation = _fixture.Track(new Mutation<string, int>(
            mutationFn: async (id) => $"Result-{id}"
        ));

        // Act
        await mutation.ExecuteAsync(123);

        // Assert
        mutation.IsIdle.Should().BeFalse();
        mutation.IsLoading.Should().BeFalse();
        mutation.IsSuccess.Should().BeTrue();
        mutation.IsError.Should().BeFalse();
        mutation.Data.Should().Be("Result-123");
        mutation.Variables.Should().Be(123);
        mutation.Error.Should().BeNull();
        mutation.CanExecute.Should().BeTrue();
    }

    #endregion

    #region Callback Tests

    [Fact]
    public async Task Mutation_OnSuccess_TriggersCallback()
    {
        // Arrange
        string? capturedData = null;
        int? capturedVars = null;

        var mutation = _fixture.Track(new Mutation<string, int>(
            mutationFn: async (id) => $"success-{id}",
            onSuccess: (data, vars) =>
            {
                capturedData = data;
                capturedVars = vars;
            }
        ));

        // Act
        await mutation.ExecuteAsync(42);

        // Assert
        capturedData.Should().Be("success-42");
        capturedVars.Should().Be(42);
    }

    [Fact]
    public async Task Mutation_OnError_TriggersCallback()
    {
        // Arrange
        Exception? capturedError = null;
        int? capturedVars = null;

        var mutation = _fixture.Track(new Mutation<string, int>(
            mutationFn: (id) => throw new InvalidOperationException($"Error-{id}"),
            onError: (error, vars) =>
            {
                capturedError = error;
                capturedVars = vars;
            }
        ));

        // Act
        await mutation.ExecuteAsync(42);

        // Assert
        capturedError.Should().BeOfType<InvalidOperationException>();
        capturedError!.Message.Should().Contain("42");
        capturedVars.Should().Be(42);
    }

    [Fact]
    public async Task Mutation_OnSettled_TriggersAfterSuccessOrError()
    {
        // Arrange
        var settledCount = 0;

        var mutation = _fixture.Track(new Mutation<string, int>(
            mutationFn: async (id) => id > 0 ? "success" : throw new Exception("fail"),
            onSettled: (data, vars) => settledCount++
        ));

        // Act
        await mutation.ExecuteAsync(1); // Success
        await mutation.ExecuteAsync(-1); // Error

        // Assert
        settledCount.Should().Be(2);
    }

    #endregion

    #region Cache Invalidation Tests

    [Fact]
    public async Task Mutation_WithInvalidates_InvalidatesCacheEntries()
    {
        // Arrange
        var query = _fixture.CreateQuery(
            cacheKey: "todos:list",
            fetcher: TestDataBuilder.CreateFetcher("initial-data")
        );

        await query.FetchAsync();
        query.Data.Should().Be("initial-data");

        var mutation = _fixture.Track(new Mutation<bool, int>(
            mutationFn: async (id) =>
            {
                await Task.Delay(10);
                return true;
            },
            invalidates: new[] { "todos:" }
        ));

        // Act
        await mutation.ExecuteAsync(1);

        // Verify cache was removed
        var cacheResult = await _fixture.CacheProvider.GetAsync<string>("todos:list");
        cacheResult.Should().BeNull("cache entry should be removed by invalidation");

        // Wait for invalidation to propagate and set IsStale
        var wasStale = await AsyncTestHelpers.WaitForConditionAsync(
            () => query.IsStale,
            TimeSpan.FromSeconds(2)
        );

        // Assert - query should detect invalidation
        wasStale.Should().BeTrue("invalidation should have propagated");
        query.IsStale.Should().BeTrue();
    }

    #endregion

    #region Concurrency Tests

    [Fact]
    public async Task Mutation_SequentialExecutions_TrackLatestVariables()
    {
        // Arrange
        var mutation = _fixture.Track(new Mutation<string, int>(
            mutationFn: async (id) =>
            {
                await Task.Delay(10);
                return $"result-{id}";
            }
        ));

        // Act
        await mutation.ExecuteAsync(1);
        await mutation.ExecuteAsync(2);
        await mutation.ExecuteAsync(3);

        // Assert
        mutation.Data.Should().Be("result-3");
        mutation.Variables.Should().Be(3);
    }

    [Fact]
    public async Task Mutation_ConcurrentExecutions_AreSerializedOrBothComplete()
    {
        // Arrange
        var executionCount = 0;
        var mutation = _fixture.Track(new Mutation<int, int>(
            mutationFn: async (id) =>
            {
                var current = Interlocked.Increment(ref executionCount);
                await Task.Delay(50);
                return current;
            }
        ));

        // Act - start concurrent executions
        var task1 = mutation.ExecuteAsync(1);
        var task2 = mutation.ExecuteAsync(2);

        var results = await Task.WhenAll(task1, task2);

        // Assert - both should complete
        results.Should().HaveCount(2);
        results.Should().OnlyContain(r => r.IsSuccess);
        executionCount.Should().Be(2);
    }

    #endregion

    #region Property Change Notification Tests

    [Fact]
    public async Task Mutation_PropertyChanges_RaiseNotifications()
    {
        // Arrange
        var mutation = _fixture.Track(new Mutation<string, int>(
            mutationFn: async (id) =>
            {
                await Task.Delay(50);
                return "data";
            }
        ));

        using var tracker = new PropertyChangeTracker(mutation);

        // Act
        await mutation.ExecuteAsync(1);

        // Assert
        tracker.WasChanged(nameof(mutation.IsLoading)).Should().BeTrue();
        tracker.WasChanged(nameof(mutation.IsIdle)).Should().BeTrue();
        tracker.WasChanged(nameof(mutation.Data)).Should().BeTrue();
        tracker.WasChanged(nameof(mutation.IsSuccess)).Should().BeTrue();
        tracker.WasChanged(nameof(mutation.Variables)).Should().BeTrue();
    }

    #endregion

    #region Disposal Tests

    [Fact]
    public async Task Mutation_AfterDisposal_CannotExecute()
    {
        // Arrange
        var executionCount = 0;
        var mutation = new Mutation<string, int>(
            mutationFn: async (id) =>
            {
                executionCount++;
                await Task.Delay(10);
                return "data";
            }
        );

        // Act
        mutation.Dispose();

        // Assert - should throw ObjectDisposedException
        Func<Task> act = async () => await mutation.ExecuteAsync(1);
        await act.Should().ThrowAsync<ObjectDisposedException>();
        executionCount.Should().Be(0);
    }

    [Fact]
    public void Mutation_Dispose_IsIdempotent()
    {
        // Arrange
        var mutation = new Mutation<string, int>(
            mutationFn: async (id) => "data"
        );

        // Act & Assert - should not throw
        mutation.Dispose();
        mutation.Dispose();
        mutation.Dispose();
    }

    #endregion

    #region Result Object Tests

    [Fact]
    public async Task MutationResult_Success_HasCorrectProperties()
    {
        // Arrange
        var mutation = _fixture.Track(new Mutation<string, int>(
            mutationFn: async (id) => $"data-{id}"
        ));

        // Act
        var result = await mutation.ExecuteAsync(42);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.IsError.Should().BeFalse();
        result.Data.Should().Be("data-42");
        result.Error.Should().BeNull();
    }

    [Fact]
    public async Task MutationResult_Error_HasCorrectProperties()
    {
        // Arrange
        var mutation = _fixture.Track(new Mutation<string, int>(
            mutationFn: (id) => throw new InvalidOperationException("fail")
        ));

        // Act
        var result = await mutation.ExecuteAsync(42);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.IsError.Should().BeTrue();
        result.Data.Should().BeNull();
        result.Error.Should().NotBeNull();
        result.Error.Should().BeOfType<InvalidOperationException>();
    }

    #endregion
}
