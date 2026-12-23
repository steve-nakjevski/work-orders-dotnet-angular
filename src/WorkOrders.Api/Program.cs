using WorkOrders.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("The connection string 'Default' is not set.");

builder.Services.AddInfrastructure(connectionString);

var app = builder.Build();

app.MapHealthChecks("/api/health");

app.Run();
