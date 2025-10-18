using FluentAssertions;
using QueryKit.Core.Mutations;

namespace QueryKit.Core.Tests.Mutations;

public class MutationTests
{
    [Fact]
    public async Task Mutation_Success_UpdatesState()
    {
        // Arrange
        var mutation = new Mutation<string, int>(
            mutationFn: async (id) =>
            {
                await Task.Delay(10);
                return $"Result: {id}";
            }
        );

        // Act
        var result = await mutation.ExecuteAsync(42);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Data.Should().Be("Result: 42");
        mutation.IsSuccess.Should().BeTrue();
        mutation.Data.Should().Be("Result: 42");
        mutation.IsLoading.Should().BeFalse();
    }

    [Fact]
    public async Task Mutation_Error_SetsErrorState()
    {
        // Arrange
        var mutation = new Mutation<string, int>(
            mutationFn: (id) => throw new InvalidOperationException("Test error")
        );

        // Act
        var result = await mutation.ExecuteAsync(42);

        // Assert
        result.IsError.Should().BeTrue();
        mutation.IsError.Should().BeTrue();
        mutation.Error.Should().BeOfType<InvalidOperationException>();
        mutation.IsSuccess.Should().BeFalse();
    }

    [Fact]
    public async Task Mutation_OnSuccess_TriggersCallback()
    {
        // Arrange
        var callbackTriggered = false;
        var mutation = new Mutation<string, int>(
            mutationFn: async (id) => "success",
            onSuccess: (data, vars) => callbackTriggered = true
        );

        // Act
        await mutation.ExecuteAsync(1);

        // Assert
        callbackTriggered.Should().BeTrue();
    }

    [Fact]
    public void Mutation_Reset_ClearsState()
    {
        // Arrange
        var mutation = new Mutation<string, int>(
            mutationFn: async (id) => "data"
        );

        mutation.ExecuteAsync(1).Wait();

        // Act
        mutation.Reset();

        // Assert
        mutation.IsIdle.Should().BeTrue();
        mutation.IsSuccess.Should().BeFalse();
        mutation.Data.Should().BeNull();
    }
}
