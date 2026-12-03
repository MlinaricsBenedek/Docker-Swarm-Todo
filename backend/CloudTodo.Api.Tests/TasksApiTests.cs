using System.Net;
using System.Net.Http.Json;
using CloudTodo.Api.Data;
using CloudTodo.Api.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace CloudTodo.Api.Tests;

public sealed class TasksApiTests
{
    [Fact]
    public async Task Crud_and_completion_use_the_same_persisted_task()
    {
        await using var factory = new TestFactory();
        using var client = factory.CreateClient();

        var created = await client.PostAsJsonAsync("/api/tasks", new TodoRequest
        {
            Title = "  Docker  ",
            Description = "Swarm"
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var item = await created.Content.ReadFromJsonAsync<TodoItem>();
        Assert.NotNull(item);
        Assert.Equal("Docker", item.Title);
        Assert.False(item.IsCompleted);
        Assert.Equal(DateTimeKind.Utc, item.CreatedAt.Kind);
        Assert.NotNull(created.Headers.Location);

        var get = await client.GetFromJsonAsync<TodoItem>($"/api/tasks/{item.Id}");
        Assert.NotNull(get);
        Assert.Equal(item.Id, get.Id);
        Assert.Single((await client.GetFromJsonAsync<List<TodoItem>>("/api/tasks"))!);

        var updated = await client.PutAsJsonAsync($"/api/tasks/{item.Id}", new TodoRequest
        {
            Title = "Updated",
            Description = null,
            IsCompleted = true
        });
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        var afterUpdate = await client.GetFromJsonAsync<TodoItem>($"/api/tasks/{item.Id}");
        Assert.NotNull(afterUpdate);
        Assert.Equal("Updated", afterUpdate.Title);
        Assert.True(afterUpdate.IsCompleted);
        Assert.Equal(item.CreatedAt, afterUpdate.CreatedAt);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/tasks/{item.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/tasks/{item.Id}")).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<List<TodoItem>>("/api/tasks"))!);
    }

    [Fact]
    public async Task Invalid_requests_and_missing_tasks_return_client_errors()
    {
        await using var factory = new TestFactory();
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/tasks", new { title = "   " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/tasks", new { title = new string('x', 101) })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync("/api/tasks", new { title = "Task", description = new string('x', 501) })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.PutAsJsonAsync("/api/tasks/99", new { title = "Task" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/tasks/99")).StatusCode);
    }

    [Fact]
    public void Sql_server_model_matches_migration_snapshot()
    {
        var options = new DbContextOptionsBuilder<TodoDbContext>()
            .UseSqlServer("Server=localhost;Database=CloudTodo;Integrated Security=true;TrustServerCertificate=true")
            .Options;
        using var context = new TodoDbContext(options);
        Assert.False(context.Database.HasPendingModelChanges());
        var script = context.GetService<IMigrator>().GenerateScript();
        Assert.Contains("CREATE TABLE [Tasks]", script);
        Assert.Contains("__EFMigrationsHistory", script);
    }

    private sealed class TestFactory : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection connection = new("DataSource=:memory:");

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("ConnectionStrings:CloudTodo", "Server=unused;Database=unused");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<TodoDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<TodoDbContext>>();
                connection.Open();
                services.AddDbContext<TodoDbContext>(options => options.UseSqlite(connection));
                using var scope = services.BuildServiceProvider().CreateScope();
                scope.ServiceProvider.GetRequiredService<TodoDbContext>().Database.EnsureCreated();
            });
        }

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
