using System.Net.Http;
using TodoApp.Wpf.Models;

namespace TodoApp.Wpf.Services;

/// <summary>
/// Mock implementation of ITodoService that simulates network latency.
/// Demonstrates QueryKit with realistic async behavior.
/// </summary>
public class MockTodoService : ITodoService
{
    private readonly List<TodoItem> _todos = new();
    private int _nextId = 1;
    private readonly Random _random = new();

    public MockTodoService()
    {
        // Seed with some initial data
        _todos.AddRange(new[]
        {
            new TodoItem { Id = _nextId++, Title = "Learn QueryKit", Description = "Understand how to use QueryKit in WPF", Priority = TodoPriority.High },
            new TodoItem { Id = _nextId++, Title = "Build a demo app", Description = "Create a sample WPF application", Priority = TodoPriority.Medium },
            new TodoItem { Id = _nextId++, Title = "Test caching", Description = "Verify that caching works correctly", Priority = TodoPriority.Low },
            new TodoItem { Id = _nextId++, Title = "Implement search", Description = "Add search functionality with debouncing", Priority = TodoPriority.Medium },
            new TodoItem { Id = _nextId++, Title = "Add error handling", Description = "Handle network errors gracefully", Priority = TodoPriority.High, IsCompleted = true, CompletedAt = DateTime.UtcNow.AddHours(-2) },
        });
    }

    public async Task<List<TodoItem>> GetTodosAsync(string? searchQuery = null, CancellationToken ct = default)
    {
        // Simulate network latency
        await Task.Delay(_random.Next(300, 800), ct);

        // Simulate occasional errors (5% chance)
        if (_random.Next(100) < 5)
        {
            throw new HttpRequestException("Simulated network error");
        }

        var query = _todos.AsQueryable();

        if (!string.IsNullOrWhiteSpace(searchQuery))
        {
            query = query.Where(t =>
                t.Title.Contains(searchQuery, StringComparison.OrdinalIgnoreCase) ||
                (t.Description != null && t.Description.Contains(searchQuery, StringComparison.OrdinalIgnoreCase)));
        }

        return query
            .OrderByDescending(t => t.Priority)
            .ThenByDescending(t => t.CreatedAt)
            .ToList();
    }

    public async Task<TodoItem?> GetTodoByIdAsync(int id, CancellationToken ct = default)
    {
        await Task.Delay(_random.Next(100, 300), ct);
        return _todos.FirstOrDefault(t => t.Id == id);
    }

    public async Task<TodoItem> CreateTodoAsync(TodoItem todo, CancellationToken ct = default)
    {
        await Task.Delay(_random.Next(200, 500), ct);

        var newTodo = new TodoItem
        {
            Id = _nextId++,
            Title = todo.Title,
            Description = todo.Description,
            Priority = todo.Priority,
            IsCompleted = false,
            CreatedAt = DateTime.UtcNow
        };

        _todos.Add(newTodo);
        return newTodo;
    }

    public async Task<TodoItem> UpdateTodoAsync(TodoItem todo, CancellationToken ct = default)
    {
        await Task.Delay(_random.Next(200, 500), ct);

        var existing = _todos.FirstOrDefault(t => t.Id == todo.Id);
        if (existing == null)
        {
            throw new InvalidOperationException($"Todo with ID {todo.Id} not found");
        }

        existing.Title = todo.Title;
        existing.Description = todo.Description;
        existing.Priority = todo.Priority;
        existing.IsCompleted = todo.IsCompleted;
        existing.CompletedAt = todo.CompletedAt;

        return existing;
    }

    public async Task DeleteTodoAsync(int id, CancellationToken ct = default)
    {
        await Task.Delay(_random.Next(200, 400), ct);

        var todo = _todos.FirstOrDefault(t => t.Id == id);
        if (todo != null)
        {
            _todos.Remove(todo);
        }
    }

    public async Task<TodoItem> ToggleCompletedAsync(int id, CancellationToken ct = default)
    {
        await Task.Delay(_random.Next(150, 350), ct);

        var todo = _todos.FirstOrDefault(t => t.Id == id);
        if (todo == null)
        {
            throw new InvalidOperationException($"Todo with ID {id} not found");
        }

        todo.IsCompleted = !todo.IsCompleted;
        todo.CompletedAt = todo.IsCompleted ? DateTime.UtcNow : null;

        return todo;
    }
}
