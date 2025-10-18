namespace TodoApp.Wpf.Models;

/// <summary>
/// Represents a todo item in the application.
/// </summary>
public class Todo
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public TodoPriority Priority { get; set; }
}

/// <summary>
/// Priority levels for todo items.
/// </summary>
public enum TodoPriority
{
    Low = 0,
    Medium = 1,
    High = 2
}

/// <summary>
/// DTO for creating a new todo item.
/// </summary>
public class CreateTodoDto
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public TodoPriority Priority { get; set; } = TodoPriority.Medium;
}

/// <summary>
/// DTO for updating an existing todo item.
/// </summary>
public class UpdateTodoDto
{
    public int Id { get; set; }
    public string? Title { get; set; }
    public string? Description { get; set; }
    public bool? IsCompleted { get; set; }
    public TodoPriority? Priority { get; set; }
}
