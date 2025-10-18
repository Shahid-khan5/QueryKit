using System.ComponentModel;
using System.Runtime.CompilerServices;
using QueryKit.Core.Cache;

namespace QueryKit.Core.Queries;

/// <summary>
/// Core implementation of ILiveQuery that manages query execution, caching, and reactivity.
/// </summary>
public sealed class LiveQuery<T> : ILiveQuery<T>
{
    private readonly Func<Task<T>> _fetcher;
    private readonly Func<string>? _cacheKeySelector;
    private string _cacheKey;
    private readonly CacheManager _cache;
    private readonly CacheOptions _cacheOptions;
    private readonly RetryOptions _retryOptions;
    private readonly Func<T, T>? _transform;

    private T? _data;
    private Exception? _error;
    private bool _isLoading;
    private bool _isFetching;
    private bool _isSuccess;
    private bool _isError;
    private bool _isStale;

    private CancellationTokenSource? _fetchCts;
    private Task? _currentFetch;
    private readonly SemaphoreSlim _fetchLock = new(1, 1);
    private Action? _invalidationUnsubscribe;
    private Action? _invalidationCallback; // Strong reference to prevent GC
    private readonly SynchronizationContext? _syncContext; // Capture UI thread context

    public event PropertyChangedEventHandler? PropertyChanged;

    public LiveQuery(
        string cacheKey,
        Func<Task<T>> fetcher,
        CacheOptions? cacheOptions = null,
        RetryOptions? retryOptions = null,
        Func<T, T>? transform = null,
        Func<string>? cacheKeySelector = null)
    {
        _cacheKey = cacheKey ?? throw new ArgumentNullException(nameof(cacheKey));
        _fetcher = fetcher ?? throw new ArgumentNullException(nameof(fetcher));
        _cacheKeySelector = cacheKeySelector;
        _cache = CacheManager.Instance;
        _cacheOptions = cacheOptions ?? CacheOptions.Default;
        _retryOptions = retryOptions ?? RetryOptions.Default;
        _transform = transform;
        _syncContext = SynchronizationContext.Current; // Capture for UI thread marshalling

        // Subscribe to cache invalidation events
        SubscribeToInvalidation();

        // Try to load from cache immediately
        TryLoadFromCache();
    }

    private void SubscribeToInvalidation()
    {
        _invalidationUnsubscribe?.Invoke();
        
        // Create strong reference to callback to prevent GC
        _invalidationCallback = () =>
        {
            System.Diagnostics.Debug.WriteLine($"[LiveQuery] Cache invalidated for key: {_cacheKey}");
            
            // Marshal to UI thread if needed, then fetch
            if (_syncContext != null)
            {
                _syncContext.Post(_ =>
                {
                    // Fire-and-forget is OK here because we're on UI thread
                    // and exceptions will bubble to UI error handlers
                    _ = InvalidateAndFetchAsync();
                }, null);
            }
            else
            {
                // No sync context, fetch on thread pool
                Task.Run(async () =>
                {
                    try
                    {
                        await InvalidateAndFetchAsync();
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[LiveQuery] Invalidation fetch failed: {ex.Message}");
                        // Update error state
                        Error = ex;
                        IsError = true;
                    }
                });
            }
        };
        
        _invalidationUnsubscribe = _cache.OnInvalidated(_cacheKey, _invalidationCallback);
    }
    
    /// <summary>
    /// Helper method to invalidate and fetch in one operation.
    /// </summary>
    private async Task InvalidateAndFetchAsync()
    {
        _isStale = true;
        OnPropertyChanged(nameof(IsStale));
        await FetchAsync(force: true);
    }

    public T? Data
    {
        get => _data;
        private set => SetProperty(ref _data, value);
    }

    public Exception? Error
    {
        get => _error;
        private set => SetProperty(ref _error, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public bool IsFetching
    {
        get => _isFetching;
        private set => SetProperty(ref _isFetching, value);
    }

    public bool IsSuccess
    {
        get => _isSuccess;
        private set => SetProperty(ref _isSuccess, value);
    }

    public bool IsError
    {
        get => _isError;
        private set => SetProperty(ref _isError, value);
    }

    public bool IsStale
    {
        get => _isStale;
        private set => SetProperty(ref _isStale, value);
    }

    public async Task RefetchAsync()
    {
        await FetchAsync(force: true);
    }

    public async Task InvalidateAsync()
    {
        System.Diagnostics.Debug.WriteLine($"[LiveQuery] InvalidateAsync called for key: {_cacheKey}");
        _cache.Invalidate(_cacheKey);
        _isStale = true;
        await FetchAsync(force: true);
    }

    /// <summary>
    /// Updates the cache key and refetches data.
    /// This is called when query parameters change.
    /// </summary>
    internal async Task UpdateCacheKeyAsync()
    {
        if (_cacheKeySelector == null)
            return;

        var newKey = _cacheKeySelector();
        System.Diagnostics.Debug.WriteLine($"[QueryKit] UpdateCacheKey: old='{_cacheKey}', new='{newKey}'");
        
        if (newKey != _cacheKey)
        {
            _cacheKey = newKey;
            
            System.Diagnostics.Debug.WriteLine($"[QueryKit] Cache key changed! Re-subscribing and fetching...");
            
            // Re-subscribe to invalidation events with new key
            SubscribeToInvalidation();
            
            // Try to load from cache with new key
            TryLoadFromCache();
            
            // If not in cache or stale, fetch
            if (!IsSuccess || IsStale)
            {
                System.Diagnostics.Debug.WriteLine($"[QueryKit] Fetching with new key...");
                await FetchAsync(force: false);
            }
        }
    }

    /// <summary>
    /// Internal fetch method that handles caching, retries, and state management.
    /// </summary>
    public async Task FetchAsync(bool force = false)
    {
        // Check cache first
        if (!force)
        {
            var cached = _cache.Get<T>(_cacheKey);
            if (cached.HasValue)
            {
                var (cachedData, isStale) = cached.Value;
                Data = _transform != null ? _transform(cachedData) : cachedData;
                IsStale = isStale;
                IsSuccess = true;
                IsError = false;
                Error = null;

                // If data is fresh, we're done
                if (!isStale)
                {
                    return;
                }

                // Data is stale, refetch in background
            }
        }

        // Prevent concurrent fetches
        if (_currentFetch != null && !_currentFetch.IsCompleted)
        {
            await _currentFetch;
            return;
        }

        await _fetchLock.WaitAsync();
        try
        {
            _currentFetch = FetchWithRetryAsync();
            await _currentFetch;
        }
        finally
        {
            _fetchLock.Release();
        }
    }

    private async Task FetchWithRetryAsync()
    {
        // Cancel any previous fetch
        _fetchCts?.Cancel();
        _fetchCts = new CancellationTokenSource();

        var isInitialLoad = Data == null;
        IsLoading = isInitialLoad;
        IsFetching = true;
        Error = null;
        IsError = false;

        var attempt = 0;
        var delay = _retryOptions.InitialDelay;

        while (attempt < _retryOptions.MaxAttempts)
        {
            try
            {
                var result = await _fetcher();
                var transformedResult = _transform != null ? _transform(result) : result;

                // Update cache
                _cache.Set(_cacheKey, result, _cacheOptions);

                // Update state
                Data = transformedResult;
                IsSuccess = true;
                IsError = false;
                IsStale = false;
                Error = null;

                break;
            }
            catch (OperationCanceledException)
            {
                // Expected - request was cancelled
                break;
            }
            catch (Exception ex)
            {
                attempt++;

                if (attempt >= _retryOptions.MaxAttempts)
                {
                    // All retries exhausted
                    Error = ex;
                    IsError = true;
                    IsSuccess = Data != null; // Success if we have cached data
                    break;
                }

                // Wait before retry
                await Task.Delay(delay, _fetchCts.Token);

                // Calculate next delay
                if (_retryOptions.ExponentialBackoff)
                {
                    delay = TimeSpan.FromMilliseconds(
                        Math.Min(delay.TotalMilliseconds * 2, _retryOptions.MaxDelay.TotalMilliseconds)
                    );
                }
            }
        }

        IsLoading = false;
        IsFetching = false;
    }

    private void TryLoadFromCache()
    {
        var cached = _cache.Get<T>(_cacheKey);
        if (cached.HasValue)
        {
            var (cachedData, isStale) = cached.Value;
            Data = _transform != null ? _transform(cachedData) : cachedData;
            IsStale = isStale;
            IsSuccess = true;
        }
        else
        {
            // No cache hit - reset state
            IsSuccess = false;
            IsStale = false;
        }
    }

    private bool SetProperty<TValue>(ref TValue field, TValue value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<TValue>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public void Dispose()
    {
        _fetchCts?.Cancel();
        _fetchCts?.Dispose();
        _fetchLock?.Dispose();
    }
}
