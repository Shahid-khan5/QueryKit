using QueryKit.Core;
using QueryKit.Core.Cache;
using QueryKit.Core.Mutations;
using QueryKit.Core.Queries;
using TodoApp.Wpf.Models;
using TodoApp.Wpf.Services;

namespace TodoApp.Wpf.Data;

public class TodoDto
{
    public string Name { get; set; }
}
/// <summary>
/// QueryContext for managing all todo-related queries and mutations.
/// This is the central place where data fetching logic is defined.
/// </summary>
public class TodoQueryContext : QueryContext
{
    private readonly TodoApiService _api;

    public TodoQueryContext(TodoApiService api)
    {
        _api = api;
    }

    /// <summary>
    /// Query set for fetching todos with search, filter, and sort support.
    /// Usage in ViewModel: query.Todos.WithParams(() => new { search = SearchText, sort = SortBy, completed = FilterCompleted }).AsLive(this)
    /// </summary>
    public ILiveSet<List<Todo>, TodoQueryParams> Todos => Set<List<Todo>, TodoQueryParams>(
        key: (p) => $"todos:search={p.Search ?? ""}:sort={p.Sort ?? ""}:completed={p.Completed?.ToString() ?? ""}",
        fetch: async (p) => await _api.GetTodosAsync(p.Search, p.Sort, p.Completed),
        cache: new CacheOptions
        {
            StaleTime = TimeSpan.FromSeconds(30),
            CacheTime = TimeSpan.FromMinutes(5)
        },
        transform: (data, p) =>
        {
            // Client-side transformations can go here if needed
            // For now, API handles sorting
            return data;
        }
    );

    /// <summary>
    /// Mutation for creating a new todo.
    /// Automatically invalidates todo list after success.
    /// </summary>
    public IMutation<Todo, CreateTodoDto> CreateTodo => Mutation<Todo, CreateTodoDto>(
        execute: async (dto) => await _api.CreateTodoAsync(dto),
        invalidates: ["todos:"],
        onSuccess: (todo, dto) =>
        {
            // Invalidate all todo queries to trigger refetch
            InvalidatePrefix("todos:");
        }
    );

    /// <summary>
    /// Mutation for updating an existing todo.
    /// </summary>
    public IMutation<Todo, UpdateTodoDto> UpdateTodo => Mutation<Todo, UpdateTodoDto>(
        execute: async (dto) => await _api.UpdateTodoAsync(dto),
        onSuccess: (todo, dto) =>
        {
            InvalidatePrefix("todos:");
        }
    );

    /// <summary>
    /// Mutation for deleting a todo.
    /// Uses optimistic update pattern.
    /// </summary>
    public IMutation<bool, int> DeleteTodo => Mutation<bool, int>(
        execute: async (id) => await _api.DeleteTodoAsync(id),
        onSuccess: (result, id) =>
        {
            InvalidatePrefix("todos:");
        }
    );

    /// <summary>
    /// Mutation for toggling todo completion status.
    /// </summary>
    public IMutation<Todo, int> ToggleTodo => Mutation<Todo, int>(
        execute: async (id) =>
        {
            var todo = await _api.GetTodoByIdAsync(id);
            return await _api.UpdateTodoAsync(new UpdateTodoDto
            {
                Id = id,
                IsCompleted = !todo.IsCompleted
            });
        },
        onSuccess: (todo, id) =>
        {
            InvalidatePrefix("todos:");
        }
    );
}

/// <summary>
/// Parameters for the Todos query.
/// </summary>
public record TodoQueryParams
{
    public string? Search { get; init; }
    public string? Sort { get; init; }
    public bool? Completed { get; init; }
}
