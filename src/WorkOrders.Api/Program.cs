using System.Text.Json;
using System.Text.Json.Serialization;
using Scalar.AspNetCore;
using WorkOrders.Api;
using WorkOrders.Api.Auth;
using WorkOrders.Api.Customers;
using WorkOrders.Api.Dashboard;
using WorkOrders.Api.Errors;
using WorkOrders.Api.Reports;
using WorkOrders.Api.Technicians;
using WorkOrders.Api.WorkOrders;
using WorkOrders.Application;
using WorkOrders.Infrastructure;
using WorkOrders.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("The connection string 'Default' is not set.");

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddApplication(CompanyTimeZone.Read(builder.Configuration));
builder.Services.AddInfrastructure(connectionString, builder.Configuration);
builder.Services.AddCookieLogin(builder.Environment);
builder.Services.AddKeyStorage(builder.Configuration);
builder.Services.AddLoginRateLimit(builder.Configuration);

// Every error answer gets a code, also the ones the framework writes itself.
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
{
    if (Problems.DefaultCode(context.ProblemDetails.Status) is { } code)
    {
        context.ProblemDetails.Extensions.TryAdd(Problems.CodeKey, code);
    }
});

// A body that can't be read is a 400 with problem details in every environment, not an exception.
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

builder.Services.AddOpenApi();

var app = builder.Build();

// Production gets its schema from a migration bundle, not from the app.
if (app.Environment.IsDevelopmentOrDemo())
{
    await app.Services.ApplyMigrationsAsync(app.Lifetime.ApplicationStopping);
    if (app.Configuration.GetValue("SampleData:Enabled", true))
    {
        await app.Services.SeedSampleDataAsync(app.Lifetime.ApplicationStopping);
    }
}

// The order of these lines is the order of the checks: 401, 403, 429, then 400 for the antiforgery token.
// The 400 for the fields of a request comes after them, from the filter on the group below.
app.UseSecurityHeaders();
app.UseForwardedHeadersFromKnownProxies();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseWebApp();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.UseAntiforgeryCheck();

var api = app.MapGroup("/api").AddEndpointFilter<ValidationFilter>();
api.MapHealthChecks("/health").AllowAnonymous();
api.MapAuthEndpoints();
api.MapDashboardEndpoints();
api.MapTechnicianEndpoints();
api.MapCustomerEndpoints();
api.MapWorkOrderEndpoints();
api.MapReportEndpoints();

// The API description and a page to try the endpoints, for development only. They need no login,
// but the endpoints they call do.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.MapScalarApiReference().AllowAnonymous();
}

app.Run();
