using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(WorkOrders.Api.Tests.ApiFixture))]

namespace WorkOrders.Api.Tests;

/// <summary>
/// Starts one PostgreSQL container and one API for the whole test assembly.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:18").Build();
    private readonly WebApplicationFactory<Program> _baseFactory = new();
    private WebApplicationFactory<Program>? _factory;

    public string ConnectionString => _database.GetConnectionString();

    private WebApplicationFactory<Program> Factory =>
        _factory ?? throw new InvalidOperationException("The fixture is not started.");

    public HttpClient CreateClient() => Factory.CreateClient();

    /// <summary>A scope of the running API, for tests that go to the database directly.</summary>
    public AsyncServiceScope CreateScope() => Factory.Services.CreateAsyncScope();

    /// <summary>Another API with its own settings. It starts when the test first uses it.</summary>
    public WebApplicationFactory<Program> CreateFactory(
        string connectionString,
        string environment = "Development",
        params (string Key, string Value)[] settings) =>
        _baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("ConnectionStrings:Default", connectionString);
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }
        });

    public async ValueTask InitializeAsync()
    {
        await _database.StartAsync(TestContext.Current.CancellationToken);

        // All tests reach the API from the same address, so the default of 10 logins a minute would stop them.
        _factory = CreateFactory(ConnectionString, settings: ("Login:AttemptsPerMinute", "100000"));

        // Starts the API now, so the database has its tables before the first test runs.
        _ = _factory.Server;
    }

    public async ValueTask DisposeAsync()
    {
        await _baseFactory.DisposeAsync();
        await _database.DisposeAsync();
    }
}
