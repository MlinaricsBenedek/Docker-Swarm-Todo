using CloudTodo.Api.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

var isMigration = args.Contains("--migrate");
var builder = WebApplication.CreateBuilder(args.Where(arg => arg != "--migrate").ToArray());

var connectionString = builder.Configuration.GetConnectionString("CloudTodo");
var passwordFile = builder.Configuration["SqlPasswordFile"];
if (!string.IsNullOrEmpty(passwordFile))
{
    if (string.IsNullOrEmpty(connectionString))
        throw new InvalidOperationException("ConnectionStrings:CloudTodo is required.");

    var sqlConnection = new SqlConnectionStringBuilder(connectionString)
    {
        Password = File.ReadAllText(passwordFile).TrimEnd('\r', '\n')
    };
    connectionString = sqlConnection.ConnectionString;
}

if (string.IsNullOrEmpty(connectionString))
    throw new InvalidOperationException("ConnectionStrings:CloudTodo is required.");

builder.Services.AddDbContext<TodoDbContext>(options =>
    options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure()));
builder.Services.AddControllers();

var app = builder.Build();

if (isMigration)
{
    using var scope = app.Services.CreateScope();
    var database = scope.ServiceProvider.GetRequiredService<TodoDbContext>().Database;
    await database.MigrateAsync();
    return;
}

app.MapControllers();
app.Run();

public partial class Program;
