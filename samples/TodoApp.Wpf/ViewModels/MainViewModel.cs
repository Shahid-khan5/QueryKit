using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QueryKit.Core.Queries;
using TodoApp.Wpf.Data;
using TodoApp.Wpf.Models;

namespace TodoApp.Wpf.ViewModels;

/// <summary>
/// Main ViewModel for the Todo application.
/// Demonstrates automatic query reactivity based on property changes.
/// </summary>
public partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly TodoQueryContext _query;

    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private string _sortBy = "date";

    [ObservableProperty]
    private bool? _filterCompleted = null;

    [ObservableProperty]
    private string _newTodoTitle = "";

    [ObservableProperty]
    private string _newTodoDescription = "";

    [ObservableProperty]
    private TodoPriority _newTodoPriority = TodoPriority.Medium;

    [ObservableProperty]
    private Todo? _selectedTodo;

    [ObservableProperty]
    private string _statusMessage = "Ready";

    public MainViewModel(TodoQueryContext query)
    {
        _query = query;
        
        // Initialize queries with automatic reactivity
        // This is the REAL implementation - property changes auto-trigger refetch!
        Todos = _query.Todos
            .WithParams(() => new TodoQueryParams
            {
                Search = SearchText,
                Sort = SortBy,
                Completed = FilterCompleted
            })
            .AsLive(this);
        
        // Subscribe to query data changes
        Todos.PropertyChanged += OnTodosQueryChanged;
    }

    /// <summary>
    /// The live query - automatically updates when SearchText, SortBy, or FilterCompleted changes!
    /// </summary>
    public ILiveQuery<List<Todo>> Todos { get; }

    /// <summary>
    /// Current statistics data.
    /// </summary>
    public object? Statistics => null; // TODO: Implement statistics query

    /// <summary>
    /// Indicates if data is loading.
    /// </summary>
    public bool IsLoading => Todos?.IsLoading ?? false;

    /// <summary>
    /// Indicates if data is fetching (including background refresh).
    /// </summary>
    public bool IsFetching => Todos?.IsFetching ?? false;

    /// <summary>
    /// Error message if query failed.
    /// </summary>
    public string? ErrorMessage => Todos?.Error?.Message;

    /// <summary>
    /// Indicates if there's an error.
    /// </summary>
    public bool HasError => Todos?.IsError ?? false;

    [RelayCommand]
    private async Task AddTodo()
    {
        if (string.IsNullOrWhiteSpace(NewTodoTitle))
        {
            StatusMessage = "Please enter a title";
            return;
        }

        var dto = new CreateTodoDto
        {
            Title = NewTodoTitle,
            Description = NewTodoDescription,
            Priority = NewTodoPriority
        };

        StatusMessage = "Creating todo...";
        var result = await _query.CreateTodo.ExecuteAsync(dto);

        if (result.IsSuccess)
        {
            StatusMessage = $"Created: {result.Data!.Title}";
            NewTodoTitle = "";
            NewTodoDescription = "";
            NewTodoPriority = TodoPriority.Medium;
        }
        else
        {
            StatusMessage = $"Error: {result.Error?.Message}";
        }
    }

    [RelayCommand]
    private async Task DeleteTodo(int todoId)
    {
        StatusMessage = "Deleting todo...";
        var result = await _query.DeleteTodo.ExecuteAsync(todoId);

        if (result.IsSuccess)
        {
            StatusMessage = "Todo deleted";
        }
        else
        {
            StatusMessage = $"Error: {result.Error?.Message}";
        }
    }

    [RelayCommand]
    private async Task ToggleComplete(int todoId)
    {
        StatusMessage = "Updating todo...";
        var result = await _query.ToggleTodo.ExecuteAsync(todoId);

        if (result.IsSuccess)
        {
            StatusMessage = result.Data!.IsCompleted ? "Todo completed" : "Todo reopened";
        }
        else
        {
            StatusMessage = $"Error: {result.Error?.Message}";
        }
    }

    [RelayCommand]
    private async Task EditTodo(Todo todo)
    {
        SelectedTodo = todo;
        // In a real app, this would open an edit dialog
        StatusMessage = $"Editing: {todo.Title}";
    }

    [RelayCommand]
    private async Task RefreshData()
    {
        StatusMessage = "Refreshing...";
        await Todos.RefetchAsync();
        StatusMessage = "Refreshed";
    }

    [RelayCommand]
    private void ShowAll()
    {
        FilterCompleted = null;
        StatusMessage = "Showing all todos";
    }

    [RelayCommand]
    private void ShowActive()
    {
        FilterCompleted = false;
        StatusMessage = "Showing active todos";
    }

    [RelayCommand]
    private void ShowCompleted()
    {
        FilterCompleted = true;
        StatusMessage = "Showing completed todos";
    }

    [RelayCommand]
    private void SortByDate()
    {
        SortBy = "date";
    }

    [RelayCommand]
    private void SortByTitle()
    {
        SortBy = "title";
    }

    [RelayCommand]
    private void SortByPriority()
    {
        SortBy = "priority";
    }

    private void OnTodosQueryChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Notify UI of changes to computed properties
        OnPropertyChanged(nameof(IsLoading));
        OnPropertyChanged(nameof(IsFetching));
        OnPropertyChanged(nameof(ErrorMessage));
        OnPropertyChanged(nameof(HasError));
    }

    public void Dispose()
    {
        // Unsubscribe from query events
        if (Todos != null)
        {
            Todos.PropertyChanged -= OnTodosQueryChanged;
            Todos.Dispose();
        }

        // Dispose mutations to clean up resources
        (_query.CreateTodo as IDisposable)?.Dispose();
        (_query.UpdateTodo as IDisposable)?.Dispose();
        (_query.DeleteTodo as IDisposable)?.Dispose();
        (_query.ToggleTodo as IDisposable)?.Dispose();
    }
}
