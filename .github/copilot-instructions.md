# QueryKit - AI Coding Assistant Instructions

## Project Overview

**QueryKit** is a powerful data-fetching and caching library for .NET applications, inspired by TanStack React Query. It provides declarative APIs for managing server state across MAUI, WPF, and WinForms applications.

### Core Philosophy

- **Developer Experience First**: Make common tasks simple, complex tasks possible
- **Platform Native**: Feel natural to .NET developers, not like a JavaScript port
- **Performance Critical**: Mobile-first design with aggressive optimizations
- **Type Safe**: Leverage C# type system for compile-time safety
- **Observable by Default**: Deep integration with INotifyPropertyChanged for data binding

---

## Architecture Overview

### Project Structure

```
QueryKit/
├── src/
│   ├── QueryKit.Core/           # Platform-agnostic core (netstandard2.0, net8.0)
│   ├── QueryKit.SourceGenerators/  # Roslyn source generators (netstandard2.0)
│   ├── QueryKit.Maui/           # MAUI integration (net8.0)
│   ├── QueryKit.Wpf/            # WPF integration (net8.0-windows)
│   ├── QueryKit.WinForms/       # WinForms integration (net8.0-windows)
│   └── QueryKit.DevTools/       # Developer tools and debugging
├── samples/                     # Example applications
└── tests/                       # Unit and integration tests
```

### Core Concepts

1. **Query**: Represents a cached, asynchronous request for data

   - Automatically fetches data when created
   - Caches results with configurable staleness
   - Provides observable properties for UI binding
   - Handles loading, error, and success states

2. **QueryKey**: Unique identifier for cached data

   - Record types for structural equality
   - Include all parameters that affect the result
   - Used for cache lookup and invalidation

3. **QueryClient**: Central coordinator for all queries

   - Creates and manages query instances
   - Provides cache control and invalidation
   - Singleton per application

4. **QueryCache**: Low-level storage for cached data
   - Thread-safe concurrent dictionary
   - Time-based cache eviction
   - Query deduplication

---

## Code Style & Conventions

### General Guidelines

1. **Naming Conventions**

   - Use PascalCase for public members
   - Use camelCase with underscore prefix for private fields (`_cache`)
   - Suffix interfaces with 'I' prefix (`IQuery`, `IQueryClient`)
   - Use descriptive names; avoid abbreviations

2. **File Organization**

   - One public type per file
   - File name matches type name
   - Group related files in folders (e.g., `/Queries`, `/Cache`)

3. **Documentation**
   - XML comments on all public APIs
   - Include `<summary>`, `<param>`, `<returns>`, and `<example>` tags
   - Add remarks for complex behavior
   - Include code examples for main features

### Code Patterns

#### Property Implementation with INotifyPropertyChanged

```csharp
private T? _data;

public T? Data
{
    get => _data;
    private set
    {
        if (EqualityComparer<T?>.Default.Equals(_data, value))
            return;
        _data = value;
        OnPropertyChanged();
    }
}

protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
{
    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
```

#### Async/Await Pattern

```csharp
// ALWAYS accept CancellationToken
public async Task<T> FetchAsync(CancellationToken cancellationToken = default)
{
    try
    {
        var result = await _fetcher(cancellationToken);
        return result;
    }
    catch (OperationCanceledException)
    {
        // Don't treat cancellation as error
        throw;
    }
    catch (Exception ex)
    {
        // Handle errors appropriately
        throw;
    }
}
```

#### Using ConcurrentDictionary for Thread Safety

```csharp
private readonly ConcurrentDictionary<QueryKey, object> _cache = new();

public void SetQuery<T>(QueryKey key, CachedQuery<T> value)
{
    _cache[key] = value; // Thread-safe upsert
}

public CachedQuery<T>? GetQuery<T>(QueryKey key)
{
    return _cache.TryGetValue(key, out var value)
        ? value as CachedQuery<T>
        : null;
}
```

#### Record Types for Query Keys

```csharp
// Use records for structural equality
public record TodosQueryKey(
    string? Search = null,
    TodoSortOption SortBy = TodoSortOption.CreatedDate,
    bool Descending = true
) : QueryKey
{
    public override string ToKeyString() =>
        $"todos:search={Search},sort={SortBy},desc={Descending}";
}
```

---

## Core Components Implementation Guide

### IQuery<T> Interface

**Purpose**: Public contract for all queries

**Requirements**:

- Implement INotifyPropertyChanged for data binding
- Expose Data, IsLoading, IsFetching, IsSuccess, IsError, Error
- Provide RefetchAsync() and Invalidate() methods
- All properties must be observable (raise PropertyChanged)

**Key Distinctions**:

- `IsLoading`: True only for initial load when no cached data exists
- `IsFetching`: True for any fetch, including background refetches
- `Data`: Can be null if not yet loaded
- `Error`: Only set when `IsError` is true

### Query<T> Class

**Purpose**: Core implementation of query logic

**Responsibilities**:

1. Fetch data using provided fetcher function
2. Manage loading, error, and success states
3. Update cache on successful fetch
4. Handle retry logic with exponential backoff
5. Support cancellation
6. Notify observers via PropertyChanged

**Key Implementation Details**:

```csharp
public class Query<T> : IQuery<T>
{
    // Constructor should:
    // 1. Try to load from cache
    // 2. Determine if fetch is needed (check staleness)
    // 3. Start initial fetch if needed

    private async Task FetchAsync(CancellationToken ct)
    {
        // 1. Cancel any existing fetch
        // 2. Set IsFetching = true, IsLoading = (Data == null)
        // 3. Call fetcher with cancellation token
        // 4. On success: update Data, DataUpdatedAt, IsSuccess
        // 5. Update cache
        // 6. On error: set IsError, Error, attempt retry if configured
        // 7. Finally: set IsFetching = false, IsLoading = false
    }

    private bool ShouldFetch()
    {
        // Return true if:
        // - Query is enabled
        // - No data exists OR
        // - Data is stale (age > StaleTime)
    }
}
```

### QueryClient Class

**Purpose**: Factory and coordinator for queries

**Responsibilities**:

1. Create query instances
2. Deduplicate queries with same key
3. Provide cache invalidation APIs
4. Manage query lifecycle

**Key Implementation Details**:

```csharp
public class QueryClient : IQueryClient
{
    private readonly ConcurrentDictionary<QueryKey, object> _activeQueries = new();

    public IQuery<T> CreateQuery<T>(QueryKey key, Func<CT, Task<T>> fetcher, QueryOptions? options)
    {
        // 1. Check if query with this key already exists
        // 2. If exists, return existing query (deduplication)
        // 3. If not, create new Query<T>
        // 4. Store in _activeQueries
        // 5. Return query
    }

    public async Task InvalidateQueriesAsync(Func<QueryKey, bool> predicate)
    {
        // 1. Find all queries matching predicate
        // 2. Invalidate cache for each
        // 3. Trigger refetch if RefetchOnInvalidate is true
    }
}
```

### QueryCache Class

**Purpose**: Low-level storage for cached query data

**Responsibilities**:

1. Store query results with timestamps
2. Provide thread-safe access
3. Support cache eviction (future: based on CacheTime)

**Key Implementation Details**:

- Use `ConcurrentDictionary<QueryKey, object>` for storage
- Store both data and timestamp
- Support type-safe retrieval with generics
- Implement invalidation by key or predicate

---

## Platform-Specific Guidelines

### MAUI Integration

**Package**: QueryKit.Maui (net8.0)

**Key Features**:

1. Service collection extensions for DI
2. Connectivity monitoring via `Connectivity` API
3. Lifecycle-aware query management
4. Memory pressure monitoring

**Example ServiceCollectionExtensions**:

```csharp
public static IServiceCollection AddQueryKit(
    this IServiceCollection services,
    Action<QueryClientOptions>? configure = null)
{
    var options = new QueryClientOptions
    {
        DefaultQueryOptions = new QueryOptions
        {
            // Mobile-optimized defaults
            StaleTime = TimeSpan.FromMinutes(3),
            CacheTime = TimeSpan.FromMinutes(30),
            RetryCount = 3
        }
    };

    configure?.Invoke(options);

    services.AddSingleton<IQueryClient>(sp => new QueryClient(options));
    services.AddSingleton<IConnectivityMonitor, MauiConnectivityMonitor>();

    return services;
}
```

**ViewModel Pattern**:

```csharp
public partial class TodosViewModel : ObservableObject
{
    private readonly IQueryClient _queryClient;

    public TodosViewModel(IQueryClient queryClient)
    {
        _queryClient = queryClient;

        // Create query as property
        TodosQuery = _queryClient.CreateQuery(
            key: "todos",
            fetcher: async ct => await FetchTodosAsync(ct)
        );
    }

    public IQuery<List<Todo>> TodosQuery { get; }

    // Commands for user actions
    [RelayCommand]
    private async Task Refresh() => await TodosQuery.RefetchAsync();
}
```

### WPF Integration

**Package**: QueryKit.Wpf (net8.0-windows)

**Key Differences from MAUI**:

1. More generous cache times (desktop has more resources)
2. Synchronous property access patterns
3. Dispatcher-aware updates

**Dispatcher Marshalling**:

```csharp
private void UpdateProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
{
    if (EqualityComparer<T>.Default.Equals(field, value))
        return;

    if (Application.Current.Dispatcher.CheckAccess())
    {
        field = value;
        OnPropertyChanged(propertyName);
    }
    else
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            field = value;
            OnPropertyChanged(propertyName);
        });
    }
}
```

### WinForms Integration

**Package**: QueryKit.WinForms (net8.0-windows)

**Key Differences**:

1. No built-in DI - provide factory pattern
2. Invoke pattern for thread marshalling
3. Manual subscription to PropertyChanged

**Thread Marshalling**:

```csharp
private void UpdateUIProperty<T>(Control control, Action action)
{
    if (control.InvokeRequired)
    {
        control.Invoke(action);
    }
    else
    {
        action();
    }
}
```

---

## Testing Guidelines

### Unit Test Structure

```csharp
public class QueryTests
{
    [Fact]
    public async Task MethodName_Scenario_ExpectedBehavior()
    {
        // Arrange
        var client = new QueryClient();
        var expectedData = "test data";

        // Act
        var query = client.CreateQuery(
            "test-key",
            async ct => expectedData
        );

        // Wait for async operations
        await Task.Delay(50);

        // Assert
        Assert.Equal(expectedData, query.Data);
        Assert.True(query.IsSuccess);
        Assert.False(query.IsLoading);
    }
}
```

### Testing Patterns

1. **Async Testing**:

   - Always use `async Task` test methods
   - Use `await Task.Delay()` to let async operations complete
   - Test both successful and error paths

2. **Mock Fetchers**:

   ```csharp
   var fetchCount = 0;
   var query = client.CreateQuery(
       "test",
       async ct =>
       {
           fetchCount++;
           await Task.Delay(10, ct);
           return "data";
       }
   );
   ```

3. **Testing Observable Properties**:
   ```csharp
   var propertyChangedFired = false;
   query.PropertyChanged += (s, e) =>
   {
       if (e.PropertyName == nameof(query.Data))
           propertyChangedFired = true;
   };
   ```

---

## Common Implementation Scenarios

### Scenario 1: Search with Debouncing

**Requirements**:

- Debounce user input (300ms)
- Include search term in query key
- Show old results while fetching new

**Implementation**:

```csharp
public partial class SearchViewModel : ObservableObject
{
    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private string _debouncedSearch = "";

    private CancellationTokenSource? _debounceCts;

    public IQuery<List<Result>>? SearchQuery { get; private set; }

    partial void OnSearchTextChanged(string value)
    {
        _debounceCts?.Cancel();
        _debounceCts = new CancellationTokenSource();

        Task.Run(async () =>
        {
            try
            {
                await Task.Delay(300, _debounceCts.Token);
                MainThread.BeginInvokeOnMainThread(() =>
                    DebouncedSearch = value);
            }
            catch (OperationCanceledException) { }
        });
    }

    partial void OnDebouncedSearchChanged(string value)
    {
        SearchQuery = _queryClient.CreateQuery(
            new SearchQueryKey(value),
            async ct => await _api.SearchAsync(value, ct),
            new QueryOptions { KeepPreviousData = true }
        );
        OnPropertyChanged(nameof(SearchQuery));
    }
}
```

### Scenario 2: Pagination/Infinite Scroll

**Requirements**:

- Load pages on demand
- Track loading state per page
- Flatten pages for display

**Implementation** (Future Feature):

```csharp
public IInfiniteQuery<TodoPage> TodosQuery { get; }

TodosQuery = _queryClient.CreateInfiniteQuery(
    key: new TodosQueryKey(),
    fetcher: async (key, pageParam, ct) =>
    {
        return await _api.GetTodosPagedAsync(
            page: pageParam,
            pageSize: 20,
            ct: ct
        );
    },
    getNextPageParam: lastPage =>
        lastPage.HasMore ? lastPage.Page + 1 : null
);

// Flatten pages
public List<Todo> AllTodos =>
    TodosQuery?.Data?.SelectMany(p => p.Items)?.ToList() ?? new();
```

### Scenario 3: Mutations with Cache Updates

**Requirements**:

- Perform write operation
- Optimistically update UI
- Invalidate affected queries
- Rollback on error

**Implementation** (Future Feature):

```csharp
public IMutation<Todo, CreateTodoRequest> CreateTodoMutation { get; }

CreateTodoMutation = _queryClient.CreateMutation(
    mutationFn: async (request, ct) =>
        await _api.CreateTodoAsync(request, ct),
    options: new MutationOptions
    {
        OnMutate = request =>
        {
            // Optimistic update
            var previousTodos = _queryClient.GetQueryData<List<Todo>>("todos");
            _queryClient.SetQueryData("todos", todos =>
            {
                todos.Add(new Todo { Title = request.Title, Id = -1 });
                return todos;
            });
            return previousTodos; // Return for rollback
        },
        OnSuccess = (newTodo, request, context) =>
        {
            // Replace optimistic todo with real one
            await _queryClient.InvalidateQueriesAsync("todos");
        },
        OnError = (error, request, context) =>
        {
            // Rollback
            _queryClient.SetQueryData("todos", context);
        }
    }
);
```

---

## Performance Considerations

### Memory Management

1. **Cache Eviction**:

   - Implement time-based eviction (CacheTime)
   - Remove unused queries after timeout
   - Be aggressive on mobile platforms

2. **Weak References** (Mobile):

   ```csharp
   // For inactive queries on mobile
   private WeakReference<Query<T>> _weakQuery;
   ```

3. **Memory Pressure Handling**:
   ```csharp
   #if __ANDROID__ || __IOS__
   MemoryPressure.Subscribe(pressure =>
   {
       if (pressure == MemoryPressureLevel.High)
           _cache.EvictStaleQueries();
   });
   #endif
   ```

### Network Optimization

1. **Request Deduplication**:

   - Same query key = same request
   - Return existing in-flight promise

2. **Cancellation**:

   - Cancel previous request when new one starts
   - Cancel when component/page unmounts
   - Cancel when app backgrounds

3. **Retry Strategy**:
   ```csharp
   RetryDelay = attempt => TimeSpan.FromSeconds(Math.Pow(2, attempt))
   ```

---

## Error Handling Philosophy

### Error Categories

1. **Network Errors** (retry): HttpRequestException, TimeoutException
2. **Client Errors** (don't retry): 4xx status codes
3. **Server Errors** (retry): 5xx status codes
4. **Cancellation** (not an error): OperationCanceledException

### Error State Management

```csharp
try
{
    var result = await _fetcher(ct);
    // Success path
    IsError = false;
    Error = null;
    IsSuccess = true;
}
catch (OperationCanceledException)
{
    // Don't update error state - this is intentional cancellation
    throw;
}
catch (Exception ex)
{
    IsError = true;
    Error = ex;
    IsSuccess = false;

    // Retry if applicable
    if (ShouldRetry(ex))
    {
        await RetryAsync(ct);
    }
}
```

---

## Documentation Requirements

### XML Documentation Template

```csharp
/// <summary>
/// Brief description of what this does.
/// </summary>
/// <typeparam name="T">Description of type parameter</typeparam>
/// <param name="key">Description of parameter</param>
/// <param name="fetcher">Function that fetches the data</param>
/// <param name="options">Optional configuration for query behavior</param>
/// <returns>An observable query that manages the data fetching lifecycle</returns>
/// <remarks>
/// Additional details about behavior, edge cases, or usage notes.
/// </remarks>
/// <example>
/// <code>
/// var query = client.CreateQuery(
///     "todos",
///     async ct => await api.GetTodosAsync(ct)
/// );
/// </code>
/// </example>
public IQuery<T> CreateQuery<T>(...)
```

---

## Source Generator Guidelines (Future)

### Attribute Design

```csharp
[AttributeUsage(AttributeTargets.Method)]
public class QueryAttribute : Attribute
{
    public string Key { get; set; }
    public int StaleTime { get; set; } = 300; // seconds
    public int CacheTime { get; set; } = 1800;
    public int RetryCount { get; set; } = 3;
}
```

### Usage Pattern

```csharp
public partial class TodosViewModel : ObservableObject
{
    [Query("todos", StaleTime = 300)]
    private async Task<List<Todo>> GetTodos(CancellationToken ct)
        => await _api.GetTodosAsync(ct);

    // Generator creates:
    // - public IQuery<List<Todo>> TodosQuery { get; }
    // - Initialization in constructor
    // - RefetchCommand
}
```

---

## Questions to Ask When Implementing

1. **Thread Safety**: Does this code access shared state? Use ConcurrentDictionary or locks.

2. **Cancellation**: Does this async operation need cancellation? Add CancellationToken parameter.

3. **Observable**: Will UI bind to this property? Implement INotifyPropertyChanged.

4. **Platform Specific**: Does this behave differently on mobile vs desktop? Check DeviceInfo.Platform.

5. **Memory**: Could this leak memory? Use weak references or ensure cleanup.

6. **Error Handling**: What errors can occur? Handle appropriately (retry, report, or ignore).

7. **Performance**: Will this be called frequently? Optimize or cache.

---

## Code Review Checklist

When reviewing or generating code, ensure:

- [ ] All public APIs have XML documentation
- [ ] Async methods accept CancellationToken
- [ ] Observable properties raise PropertyChanged
- [ ] Thread-safe access to shared state
- [ ] Proper error handling (try-catch, retry logic)
- [ ] Unit tests for new functionality
- [ ] Platform-specific code is appropriately conditional
- [ ] Memory cleanup (dispose, cancel, clear references)
- [ ] Consistent naming and style
- [ ] No unnecessary allocations in hot paths

---

## Example: Complete Query Implementation

```csharp
namespace QueryKit.Core;

/// <summary>
/// Represents a cached query for async data fetching with automatic caching,
/// loading states, and error handling.
/// </summary>
/// <typeparam name="T">The type of data returned by the query</typeparam>
public class Query<T> : IQuery<T>
{
    private readonly QueryKey _key;
    private readonly Func<CancellationToken, Task<T>> _fetcher;
    private readonly QueryOptions _options;
    private readonly IQueryCache _cache;
    private CancellationTokenSource? _fetchCts;
    private int _retryCount;

    // Backing fields
    private T? _data;
    private bool _isLoading;
    private bool _isFetching;
    private bool _isSuccess;
    private bool _isError;
    private Exception? _error;
    private DateTime? _dataUpdatedAt;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Creates a new query instance.
    /// </summary>
    /// <param name="key">Unique identifier for this query</param>
    /// <param name="fetcher">Function to fetch the data</param>
    /// <param name="options">Configuration options</param>
    /// <param name="cache">Cache storage</param>
    public Query(
        QueryKey key,
        Func<CancellationToken, Task<T>> fetcher,
        QueryOptions options,
        IQueryCache cache)
    {
        _key = key ?? throw new ArgumentNullException(nameof(key));
        _fetcher = fetcher ?? throw new ArgumentNullException(nameof(fetcher));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));

        // Try to load from cache
        LoadFromCache();

        // Start initial fetch if needed
        if (ShouldFetch())
        {
            _ = FetchAsync();
        }
    }

    /// <inheritdoc />
    public T? Data
    {
        get => _data;
        private set
        {
            if (EqualityComparer<T?>.Default.Equals(_data, value))
                return;
            _data = value;
            OnPropertyChanged();
        }
    }

    /// <inheritdoc />
    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (_isLoading == value) return;
            _isLoading = value;
            OnPropertyChanged();
        }
    }

    /// <inheritdoc />
    public bool IsFetching
    {
        get => _isFetching;
        private set
        {
            if (_isFetching == value) return;
            _isFetching = value;
            OnPropertyChanged();
        }
    }

    /// <inheritdoc />
    public bool IsSuccess
    {
        get => _isSuccess;
        private set
        {
            if (_isSuccess == value) return;
            _isSuccess = value;
            OnPropertyChanged();
        }
    }

    /// <inheritdoc />
    public bool IsError
    {
        get => _isError;
        private set
        {
            if (_isError == value) return;
            _isError = value;
            OnPropertyChanged();
        }
    }

    /// <inheritdoc />
    public Exception? Error
    {
        get => _error;
        private set
        {
            if (_error == value) return;
            _error = value;
            OnPropertyChanged();
        }
    }

    /// <inheritdoc />
    public DateTime? DataUpdatedAt
    {
        get => _dataUpdatedAt;
        private set
        {
            if (_dataUpdatedAt == value) return;
            _dataUpdatedAt = value;
            OnPropertyChanged();
        }
    }

    /// <inheritdoc />
    public async Task RefetchAsync(CancellationToken cancellationToken = default)
    {
        await FetchAsync(cancellationToken);
    }

    /// <inheritdoc />
    public void Invalidate()
    {
        _cache.InvalidateQuery(_key);
        if (_options.RefetchOnInvalidate)
        {
            _ = FetchAsync();
        }
    }

    private void LoadFromCache()
    {
        var cached = _cache.GetQuery<T>(_key);
        if (cached != null)
        {
            Data = cached.Data;
            DataUpdatedAt = cached.UpdatedAt;
            IsSuccess = true;
        }
    }

    private bool ShouldFetch()
    {
        if (!_options.Enabled)
            return false;

        if (Data == null)
            return true;

        if (_dataUpdatedAt == null)
            return true;

        var age = DateTime.UtcNow - _dataUpdatedAt.Value;
        return age > _options.StaleTime;
    }

    private async Task FetchAsync(CancellationToken externalCt = default)
    {
        // Cancel any existing fetch
        _fetchCts?.Cancel();
        _fetchCts = new CancellationTokenSource();

        // Combine cancellation tokens
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(
            externalCt, _fetchCts.Token);

        IsFetching = true;
        IsLoading = Data == null;
        IsError = false;
        Error = null;

        try
        {
            var result = await _fetcher(linkedCts.Token);

            Data = result;
            DataUpdatedAt = DateTime.UtcNow;
            IsSuccess = true;
            IsError = false;
            Error = null;
            _retryCount = 0;

            // Update cache
            _cache.SetQuery(_key, new CachedQuery<T>
            {
                Data = result,
                UpdatedAt = DateTime.UtcNow
            });

            // Success callback
            _options.OnSuccess?.Invoke(result);
        }
        catch (OperationCanceledException)
        {
            // Intentional cancellation - don't update error state
        }
        catch (Exception ex)
        {
            IsError = true;
            Error = ex;

            // Error callback
            _options.OnError?.Invoke(ex);

            // Retry logic
            if (ShouldRetry(ex))
            {
                var delay = _options.RetryDelay?.Invoke(_retryCount)
                    ?? TimeSpan.FromSeconds(Math.Pow(2, _retryCount));

                await Task.Delay(delay, linkedCts.Token);
                _retryCount++;
                await FetchAsync(externalCt);
            }
        }
        finally
        {
            IsFetching = false;
            IsLoading = false;
        }
    }

    private bool ShouldRetry(Exception ex)
    {
        if (_retryCount >= _options.RetryCount)
            return false;

        if (_options.ShouldRetry != null)
            return _options.ShouldRetry(_retryCount, ex);

        // Default: retry on network errors
        return ex is HttpRequestException or TimeoutException;
    }

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
```

---

## When in Doubt

1. **Look at React Query**: Check how TanStack React Query handles it
2. **Stay .NET Native**: Make it feel like idiomatic C#, not JavaScript
3. **Optimize for Mobile**: Assume limited resources
4. **Ask Questions**: Better to clarify than assume
5. **Write Tests**: If you can't test it easily, the API is wrong

---

## Success Criteria

Generated code should:

- Compile without errors on net8.0
- Follow all conventions in this document
- Include comprehensive XML documentation
- Be thread-safe where required
- Handle errors gracefully
- Work across MAUI, WPF, and WinForms
- Feel natural to experienced .NET developers
