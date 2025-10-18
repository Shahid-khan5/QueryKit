using TodoApp.Wpf.Models;

namespace TodoApp.Wpf.Services;

/// <summary>
/// Mock API service that simulates HTTP calls with in-memory data storage.
/// In a real app, this would make actual HTTP requests to a backend API.
/// </summary>
public class TodoApiService
{
    private readonly List<Todo> _todos = new();
    private int _nextId = 1;
    private readonly Random _random = new();

    public TodoApiService()
    {
        // Seed with sample data
        SeedData();
    }

    public async Task<List<Todo>> GetTodosAsync(string? search = null, string? sortBy = null, bool? completed = null)
    {
        // Simulate network delay
        await Task.Delay(_random.Next(100, 500));

        var query = _todos.AsEnumerable();

        // Filter by search text
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(t => 
                t.Title.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                t.Description.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        // Filter by completed status
        if (completed.HasValue)
        {
            query = query.Where(t => t.IsCompleted == completed.Value);
        }

        // Sort
        query = sortBy?.ToLower() switch
        {
            "title" => query.OrderBy(t => t.Title),
            "date" => query.OrderByDescending(t => t.CreatedAt),
            "priority" => query.OrderByDescending(t => t.Priority).ThenByDescending(t => t.CreatedAt),
            _ => query.OrderByDescending(t => t.CreatedAt)
        };

        return query.ToList();
    }

    public async Task<Todo> GetTodoByIdAsync(int id)
    {
        await Task.Delay(_random.Next(50, 200));
        
        var todo = _todos.FirstOrDefault(t => t.Id == id);
        if (todo == null)
        {
            throw new InvalidOperationException($"Todo with ID {id} not found");
        }

        return todo;
    }

    public async Task<Todo> CreateTodoAsync(CreateTodoDto dto)
    {
        await Task.Delay(_random.Next(100, 300));

        var todo = new Todo
        {
            Id = _nextId++,
            Title = dto.Title,
            Description = dto.Description,
            Priority = dto.Priority,
            IsCompleted = false,
            CreatedAt = DateTime.Now
        };

        _todos.Add(todo);
        return todo;
    }

    public async Task<Todo> UpdateTodoAsync(UpdateTodoDto dto)
    {
        await Task.Delay(_random.Next(100, 300));

        var todo = _todos.FirstOrDefault(t => t.Id == dto.Id);
        if (todo == null)
        {
            throw new InvalidOperationException($"Todo with ID {dto.Id} not found");
        }

        if (dto.Title != null) todo.Title = dto.Title;
        if (dto.Description != null) todo.Description = dto.Description;
        if (dto.Priority.HasValue) todo.Priority = dto.Priority.Value;
        
        if (dto.IsCompleted.HasValue)
        {
            todo.IsCompleted = dto.IsCompleted.Value;
            todo.CompletedAt = dto.IsCompleted.Value ? DateTime.Now : null;
        }

        return todo;
    }

    public async Task<bool> DeleteTodoAsync(int id)
    {
        await Task.Delay(_random.Next(100, 300));

        var todo = _todos.FirstOrDefault(t => t.Id == id);
        if (todo == null)
        {
            return false;
        }

        _todos.Remove(todo);
        return true;
    }

    public async Task<TodoStatistics> GetStatisticsAsync()
    {
        await Task.Delay(_random.Next(50, 150));

        return new TodoStatistics
        {
            Total = _todos.Count,
            Completed = _todos.Count(t => t.IsCompleted),
            Active = _todos.Count(t => !t.IsCompleted),
            HighPriority = _todos.Count(t => t.Priority == TodoPriority.High && !t.IsCompleted)
        };
    }

    private void SeedData()
    {
        var sampleTodos = new[]
        {
            new Todo { Id = _nextId++, Title = "Buy groceries", Description = "Milk, eggs, bread, and coffee", Priority = TodoPriority.Medium, CreatedAt = DateTime.Now.AddDays(-3) },
            new Todo { Id = _nextId++, Title = "Finish project report", Description = "Complete the Q4 analysis report for management", Priority = TodoPriority.High, CreatedAt = DateTime.Now.AddDays(-2) },
            new Todo { Id = _nextId++, Title = "Call dentist", Description = "Schedule annual checkup appointment", Priority = TodoPriority.Low, CreatedAt = DateTime.Now.AddDays(-1) },
            new Todo { Id = _nextId++, Title = "Review pull requests", Description = "Review team's code changes on GitHub", Priority = TodoPriority.High, CreatedAt = DateTime.Now.AddHours(-5), IsCompleted = true, CompletedAt = DateTime.Now.AddHours(-2) },
            new Todo { Id = _nextId++, Title = "Plan weekend trip", Description = "Research hotels and activities", Priority = TodoPriority.Low, CreatedAt = DateTime.Now.AddHours(-3) },
            new Todo { Id = _nextId++, Title = "Update documentation", Description = "Document new API endpoints", Priority = TodoPriority.Medium, CreatedAt = DateTime.Now.AddHours(-1) },
        };

        _todos.AddRange(sampleTodos);
    }
}

public class TodoStatistics
{
    public int Total { get; set; }
    public int Completed { get; set; }
    public int Active { get; set; }
    public int HighPriority { get; set; }
}
