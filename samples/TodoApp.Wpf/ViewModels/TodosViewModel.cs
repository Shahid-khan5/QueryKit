using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QueryKit.Core;
using TodoApp.Wpf.Models;
using TodoApp.Wpf.QueryKeys;
using TodoApp.Wpf.Services;

namespace TodoApp.Wpf.ViewModels;

/// <summary>
/// ViewModel for the main todos list.
/// Demonstrates QueryKit features: caching, search with debouncing, optimistic updates.
/// </summary>
public partial class TodosViewModel : ObservableObject
{
    private readonly IQueryClient _queryClient;
    private readonly ITodoService _todoService;
    private CancellationTokenSource? _searchDebounce;

    public TodosViewModel(IQueryClient queryClient, ITodoService todoService)
    {
        _queryClient = queryClient;
        _todoService = todoService;

        // Create initial query
        UpdateTodosQuery();
    }

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _newTodoTitle = string.Empty;

    [ObservableProperty]
    private IQuery<List<TodoItem>>? _todosQuery;

    /// <summary>
    /// Handles search text changes with 300ms debouncing.
    /// </summary>
    partial void OnSearchTextChanged(string value)
    {
        // Cancel previous debounce
        _searchDebounce?.Cancel();
        _searchDebounce = new CancellationTokenSource();

        var cts = _searchDebounce;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(300, cts.Token);

                // Update query on UI thread
                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    UpdateTodosQuery();
                });
            }
            catch (OperationCanceledException)
            {
                // Debounce cancelled, ignore
            }
        });
    }

    private void UpdateTodosQuery()
    {
        var searchQuery = string.IsNullOrWhiteSpace(SearchText) ? null : SearchText;

        TodosQuery = _queryClient.CreateQuery(
            new TodosQueryKey(searchQuery),
            async ct => await _todoService.GetTodosAsync(searchQuery, ct),
            new QueryOptions
            {
                StaleTime = TimeSpan.FromMinutes(2),
                KeepPreviousData = true // Keep old results while fetching new ones
            }
        );
    }

    /// <summary>
    /// Adds a new todo with optimistic update.
    /// </summary>
    [RelayCommand]
    private async Task AddTodoAsync()
    {
        if (string.IsNullOrWhiteSpace(NewTodoTitle))
            return;

        var newTodo = new TodoItem
        {
            Id = -1, // Temporary ID
            Title = NewTodoTitle,
            CreatedAt = DateTime.UtcNow
        };

        try
        {
            // Optimistic update - add to UI immediately
            var currentData = _queryClient.GetQueryData<List<TodoItem>>(new TodosQueryKey(null));
            if (currentData != null)
            {
                var optimisticData = new List<TodoItem>(currentData) { newTodo };
                _queryClient.SetQueryData(new TodosQueryKey(null), optimisticData);
            }

            // Actually create on server
            var created = await _todoService.CreateTodoAsync(newTodo);

            // Invalidate to refetch with real data
            await _queryClient.InvalidateQueriesAsync(
                new QueryFilters { Predicate = key => key is TodosQueryKey }
            );

            // Clear input
            NewTodoTitle = string.Empty;
        }
        catch (Exception ex)
        {
            // Rollback on error
            await _queryClient.InvalidateQueriesAsync(
                new QueryFilters { Predicate = key => key is TodosQueryKey }
            );

            System.Windows.MessageBox.Show($"Failed to add todo: {ex.Message}", "Error");
        }
    }

    /// <summary>
    /// Toggles todo completion with optimistic update.
    /// </summary>
    [RelayCommand]
    private async Task ToggleTodoAsync(TodoItem todo)
    {
        try
        {
            // Optimistic update
            var currentData = _queryClient.GetQueryData<List<TodoItem>>(new TodosQueryKey(null));
            if (currentData != null)
            {
                var optimisticData = currentData.Select(t =>
                {
                    if (t.Id == todo.Id)
                    {
                        return new TodoItem
                        {
                            Id = t.Id,
                            Title = t.Title,
                            Description = t.Description,
                            Priority = t.Priority,
                            IsCompleted = !t.IsCompleted,
                            CompletedAt = !t.IsCompleted ? DateTime.UtcNow : null,
                            CreatedAt = t.CreatedAt
                        };
                    }
                    return t;
                }).ToList();

                _queryClient.SetQueryData(new TodosQueryKey(null), optimisticData);
            }

            // Actually toggle on server
            await _todoService.ToggleCompletedAsync(todo.Id);

            // Invalidate to get fresh data
            await _queryClient.InvalidateQueriesAsync(
                new QueryFilters { Predicate = key => key is TodosQueryKey }
            );
        }
        catch (Exception ex)
        {
            // Rollback on error
            await _queryClient.InvalidateQueriesAsync(
                new QueryFilters { Predicate = key => key is TodosQueryKey }
            );

            System.Windows.MessageBox.Show($"Failed to toggle todo: {ex.Message}", "Error");
        }
    }

    /// <summary>
    /// Deletes a todo with optimistic update.
    /// </summary>
    [RelayCommand]
    private async Task DeleteTodoAsync(TodoItem todo)
    {
        try
        {
            // Optimistic update - remove from UI immediately
            var currentData = _queryClient.GetQueryData<List<TodoItem>>(new TodosQueryKey(null));
            if (currentData != null)
            {
                var optimisticData = currentData.Where(t => t.Id != todo.Id).ToList();
                _queryClient.SetQueryData(new TodosQueryKey(null), optimisticData);
            }

            // Actually delete on server
            await _todoService.DeleteTodoAsync(todo.Id);

            // Invalidate to confirm deletion
            await _queryClient.InvalidateQueriesAsync(
                new QueryFilters { Predicate = key => key is TodosQueryKey }
            );
        }
        catch (Exception ex)
        {
            // Rollback on error
            await _queryClient.InvalidateQueriesAsync(
                new QueryFilters { Predicate = key => key is TodosQueryKey }
            );

            System.Windows.MessageBox.Show($"Failed to delete todo: {ex.Message}", "Error");
        }
    }

    /// <summary>
    /// Manually refreshes the todos list.
    /// </summary>
    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (TodosQuery != null)
        {
            await TodosQuery.RefetchAsync();
        }
    }
}
