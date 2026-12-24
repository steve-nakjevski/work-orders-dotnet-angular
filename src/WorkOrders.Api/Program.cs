using WorkOrders.Infrastructure;
using WorkOrders.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("The connection string 'Default' is not set.");

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddInfrastructure(connectionString);

var app = builder.Build();

// Production gets its schema from a migration bundle, not from the app.
var isLocal = app.Environment.IsDevelopment() || app.Environment.IsEnvironment("Demo");
if (isLocal)
{
    await app.Services.ApplyMigrationsAsync(app.Lifetime.ApplicationStopping);
}

app.MapHealthChecks("/api/health");

app.Run();
