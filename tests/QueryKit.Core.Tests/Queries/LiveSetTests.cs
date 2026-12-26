using FluentAssertions;
using QueryKit.Core.Cache;
using QueryKit.Core.Queries;
using QueryKit.Core.Tests.Fixtures;
using QueryKit.Core.Tests.Helpers;

namespace QueryKit.Core.Tests.Queries;

public class LiveSetTests : IClassFixture<QueryTestFixture>
{
    private readonly QueryTestFixture _fixture;

    public LiveSetTests(QueryTestFixture fixture)
    {
        _fixture = fixture;
    }

    #region Basic Reactive Query Tests

    [Fact]
    public async Task LiveQuery_PropertyChange_TriggersRefetch()
    {
        // Arrange
        var vm = new TestViewModel { SearchText = "initial" };
        var fetchCount = 0;

        var liveSet = new LiveSet<List<string>, TestQueryParams>(
            keyBuilder: p => $"test:search={p.Search}",
            fetcher: async p =>
            {
                fetchCount++;
                await Task.Delay(10);
                return new List<string> { p.Search ?? "none" };
            },
            cacheOptions: CacheOptionsFactory.NoCache,
            transform: null
        );

        var query = _fixture.Track(
            liveSet
                .WithParams(() => new TestQueryParams { Search = vm.SearchText })
                .AsLive(vm)
        );

        // Wait for initial fetch to complete
        await AsyncTestHelpers.WaitForConditionAsync(() => query.Data != null, TimeSpan.FromSeconds(2));
        query.Data.Should().ContainSingle().Which.Should().Be("initial");

        // Act - change property
        vm.SearchText = "updated";

        // Wait for reactive refetch
        await Task.Delay(200);

        // Assert
        fetchCount.Should().Be(2);
        query.Data.Should().ContainSingle().Which.Should().Be("updated");
    }

    [Fact]
    public async Task LiveQuery_MultiplePropertyChanges_TriggersMultipleRefetches()
    {
        // Arrange
        var vm = new TestViewModel { SearchText = "", Page = 1 };
        var fetchHistory = new List<string>();

        var liveSet = new LiveSet<string, TestQueryParams>(
            keyBuilder: p => $"test:search={p.Search}:page={p.Page}",
            fetcher: async p =>
            {
                await Task.Delay(10);
                var result = $"{p.Search}-{p.Page}";
                fetchHistory.Add(result);
                return result;
            },
            cacheOptions: CacheOptionsFactory.NoCache,
            transform: null
        );

        var query = _fixture.Track(
            liveSet
                .WithParams(() => new TestQueryParams { Search = vm.SearchText, Page = vm.Page })
                .AsLive(vm)
        );

        // Wait for initial fetch to complete
        await AsyncTestHelpers.WaitForConditionAsync(() => query.Data != null, TimeSpan.FromSeconds(2));

        // Act - change properties multiple times
        vm.SearchText = "test";
        await Task.Delay(100);

        vm.Page = 2;
        await Task.Delay(100);

        vm.SearchText = "final";
        await Task.Delay(100);

        // Assert
        fetchHistory.Should().HaveCountGreaterThan(1);
        query.Data.Should().Be("final-2");
    }

    [Fact]
    public async Task LiveQuery_UnrelatedPropertyChange_DoesNotTriggerRefetch()
    {
        // Arrange
        var vm = new TestViewModel { SearchText = "test", SortBy = "name" };
        var fetchCount = 0;

        var liveSet = new LiveSet<string, TestQueryParams>(
            keyBuilder: p => $"test:search={p.Search}",
            fetcher: async p =>
            {
                fetchCount++;
                await Task.Delay(10);
                return p.Search ?? "";
            },
            cacheOptions: CacheOptionsFactory.NoCache,
            transform: null
        );

        var query = _fixture.Track(
            liveSet
                .WithParams(() => new TestQueryParams { Search = vm.SearchText })
                .AsLive(vm)
        );

        // Wait for initial fetch
        await AsyncTestHelpers.WaitForConditionAsync(() => query.Data != null, TimeSpan.FromSeconds(2));
        var initialCount = fetchCount;

        // Act - change property NOT used in params
        vm.SortBy = "date";
        await Task.Delay(100);

        // Assert - should not refetch
        fetchCount.Should().Be(initialCount);
    }

    #endregion

    #region Cache Key Management Tests

    [Fact]
    public async Task LiveQuery_CacheKeyChanges_LoadsFromNewCache()
    {
        // Arrange
        var vm = new TestViewModel { SearchText = "first" };

        var liveSet = new LiveSet<string, TestQueryParams>(
            keyBuilder: p => $"test:search={p.Search}",
            fetcher: async p =>
            {
                await Task.Delay(10);
                return $"data-{p.Search}";
            },
            cacheOptions: CacheOptionsFactory.Slow,
            transform: null
        );

        var query = _fixture.Track(
            liveSet
                .WithParams(() => new TestQueryParams { Search = vm.SearchText })
                .AsLive(vm)
        );

        // Wait for initial fetch
        await AsyncTestHelpers.WaitForConditionAsync(() => query.Data != null, TimeSpan.FromSeconds(2));
        query.Data.Should().Be("data-first");

        // Pre-cache data for "second"
        await _fixture.CacheProvider.SetAsync(
            "test:search=second",
            "data-second",
            CacheOptionsFactory.Slow
        );

        // Act - change search text to trigger cache key change
        vm.SearchText = "second";
        await Task.Delay(100);

        // Assert - should load from cache immediately
        query.Data.Should().Be("data-second");
    }

    #endregion

    #region Transform Tests

    [Fact]
    public async Task LiveQuery_WithTransform_AppliesTransformation()
    {
        // Arrange
        var vm = new TestViewModel { SearchText = "test" };

        var liveSet = new LiveSet<List<int>, TestQueryParams>(
            keyBuilder: p => $"test:search={p.Search}",
            fetcher: async p =>
            {
                await Task.Delay(10);
                return new List<int> { 1, 2, 3, 4, 5 };
            },
            cacheOptions: CacheOptionsFactory.Slow,
            transform: (data, p) => data.Where(x => x > 2).ToList()
        );

        var query = _fixture.Track(
            liveSet
                .WithParams(() => new TestQueryParams { Search = vm.SearchText })
                .AsLive(vm)
        );

        // Act - wait for initial fetch
        await AsyncTestHelpers.WaitForConditionAsync(() => query.Data != null, TimeSpan.FromSeconds(2));

        // Assert
        query.Data.Should().BeEquivalentTo(new[] { 3, 4, 5 });
    }

    #endregion

    #region Disposal Tests

    [Fact]
    public async Task LiveQuery_AfterDisposal_StopsReactingToChanges()
    {
        // Arrange
        var vm = new TestViewModel { SearchText = "test" };
        var fetchCount = 0;

        var liveSet = new LiveSet<string, TestQueryParams>(
            keyBuilder: p => $"test:search={p.Search}",
            fetcher: async p =>
            {
                fetchCount++;
                await Task.Delay(10);
                return p.Search ?? "";
            },
            cacheOptions: CacheOptionsFactory.NoCache,
            transform: null
        );

        var query = liveSet
            .WithParams(() => new TestQueryParams { Search = vm.SearchText })
            .AsLive(vm);

        // Wait for initial fetch
        await AsyncTestHelpers.WaitForConditionAsync(() => query.Data != null, TimeSpan.FromSeconds(2));
        var countBeforeDispose = fetchCount;

        // Act
        query.Dispose();
        vm.SearchText = "changed";
        await Task.Delay(100);

        // Assert - should not refetch after disposal
        fetchCount.Should().Be(countBeforeDispose);
    }

    #endregion
}

/// <summary>
/// Test query parameters matching typical use cases.
/// </summary>
public class TestQueryParams
{
    public string? Search { get; set; }
    public int Page { get; set; }
    public bool? IsActive { get; set; }
}
