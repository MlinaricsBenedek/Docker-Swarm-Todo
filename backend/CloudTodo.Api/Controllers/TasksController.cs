using CloudTodo.Api.Data;
using CloudTodo.Api.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CloudTodo.Api.Controllers;

[ApiController]
[Route("api/tasks")]
public sealed class TasksController(TodoDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<TodoItem>>> GetAll(CancellationToken cancellationToken) =>
        await db.Tasks.AsNoTracking().OrderByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.Id).ToListAsync(cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TodoItem>> Get(int id, CancellationToken cancellationToken)
    {
        var item = await db.Tasks.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        return item is null ? NotFound() : Ok(item);
    }

    [HttpPost]
    public async Task<ActionResult<TodoItem>> Create(TodoRequest request, CancellationToken cancellationToken)
    {
        var item = new TodoItem
        {
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            IsCompleted = request.IsCompleted,
            CreatedAt = DateTime.UtcNow
        };
        db.Tasks.Add(item);
        await db.SaveChangesAsync(cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = item.Id }, item);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, TodoRequest request, CancellationToken cancellationToken)
    {
        var item = await db.Tasks.FindAsync([id], cancellationToken);
        if (item is null) return NotFound();

        item.Title = request.Title.Trim();
        item.Description = request.Description?.Trim();
        item.IsCompleted = request.IsCompleted;
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var item = await db.Tasks.FindAsync([id], cancellationToken);
        if (item is null) return NotFound();

        db.Tasks.Remove(item);
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
