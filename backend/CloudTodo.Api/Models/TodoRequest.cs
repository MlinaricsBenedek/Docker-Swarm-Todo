using System.ComponentModel.DataAnnotations;

namespace CloudTodo.Api.Models;

public sealed class TodoRequest
{
    [Required]
    [StringLength(100)]
    public string Title { get; set; } = "";

    [StringLength(500)]
    public string? Description { get; set; }

    public bool IsCompleted { get; set; }
}
