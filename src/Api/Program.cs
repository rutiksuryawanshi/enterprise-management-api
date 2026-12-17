using Enterprise.Api;
using Enterprise.Application;
using Enterprise.Domain;
using Enterprise.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

var migrate = args.Contains("--migrate");
var requireTestDb = args.Contains("--require-test-db");
var configurationArgs = args.Where(arg => arg is not ("--migrate" or "--require-test-db")).ToArray();
var builder = WebApplication.CreateBuilder(configurationArgs);
builder.Services.AddProblemDetails();
builder.Services.AddScoped<WorkItems>();
if (!migrate)
    builder.AddWorkItemAuthentication();

switch (builder.Configuration["WorkItems:Provider"] ?? "InMemory")
{
    case "InMemory" when !migrate && !requireTestDb:
        builder.Services.AddSingleton<IWorkItemStore, InMemoryWorkItemStore>();
        break;
    case "SqlServer":
        var connectionString = builder.Configuration.GetConnectionString("WorkItems");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("SqlServer storage requires the WorkItems connection string.");

        if (requireTestDb)
        {
            var database = new SqlConnectionStringBuilder(connectionString).InitialCatalog;
            if (!database.StartsWith("WorkItemsIntegration_", StringComparison.Ordinal)
                || database.Length == "WorkItemsIntegration_".Length)
                throw new InvalidOperationException("Integration tests require a dedicated WorkItemsIntegration_* database.");
        }

        builder.Services.AddDbContext<WorkItemDbContext>(options => options.UseSqlServer(connectionString));
        builder.Services.AddScoped<IWorkItemStore, SqlWorkItemStore>();
        break;
    default:
        throw new InvalidOperationException("Choose InMemory or SqlServer. Migration and SQL verification require SqlServer.");
}

await using var app = builder.Build();
if (migrate)
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<WorkItemDbContext>();
    await db.Database.MigrateAsync();
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();

var items = app.MapGroup("/api/work-items");
items.MapPost("/", async (CreateWorkItem request, WorkItems workItems, CancellationToken cancellationToken) =>
{
    var created = await workItems.CreateAsync(request.Title, cancellationToken);
    return created is null
        ? Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["title"] = [$"Enter a title of 1 to {WorkItem.MaximumTitleLength} characters after trimming."]
        })
        : Results.Created($"/api/work-items/{created.Id}", created);
}).RequireAuthorization(WorkItemAuthentication.Write);

items.MapGet("/{id:guid}", async (Guid id, WorkItems workItems, CancellationToken cancellationToken) =>
    await workItems.GetAsync(id, cancellationToken) is { } item ? Results.Ok(item) : Results.NotFound())
    .RequireAuthorization(WorkItemAuthentication.Read);

items.MapPut("/{id:guid}/completion", async (Guid id, WorkItems workItems, CancellationToken cancellationToken) =>
    await workItems.CompleteAsync(id, cancellationToken) is { } item ? Results.Ok(item) : Results.NotFound())
    .RequireAuthorization(WorkItemAuthentication.Write);

await app.RunAsync();

internal sealed record CreateWorkItem(string? Title);
