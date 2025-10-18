using TodoApp.Wpf.Models;

namespace TodoApp.Wpf.Services;

/// <summary>
/// Service interface for managing todo items.
/// </summary>
public interface ITodoService
{
    Task<List<TodoItem>> GetTodosAsync(string? searchQuery = null, CancellationToken ct = default);
    Task<TodoItem?> GetTodoByIdAsync(int id, CancellationToken ct = default);
    Task<TodoItem> CreateTodoAsync(TodoItem todo, CancellationToken ct = default);
    Task<TodoItem> UpdateTodoAsync(TodoItem todo, CancellationToken ct = default);
    Task DeleteTodoAsync(int id, CancellationToken ct = default);
    Task<TodoItem> ToggleCompletedAsync(int id, CancellationToken ct = default);
}
