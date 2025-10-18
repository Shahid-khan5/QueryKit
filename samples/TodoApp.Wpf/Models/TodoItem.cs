namespace TodoApp.Wpf.Models;

/// <summary>
/// Represents a todo item in the application.
/// </summary>
public class TodoItem
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public TodoPriority Priority { get; set; } = TodoPriority.Medium;
}

/// <summary>
/// Priority levels for todo items.
/// </summary>
public enum TodoPriority
{
    Low,
    Medium,
    High
}
