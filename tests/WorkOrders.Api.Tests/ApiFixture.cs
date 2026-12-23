using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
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

    public HttpClient CreateClient() =>
        (_factory ?? throw new InvalidOperationException("The fixture is not started.")).CreateClient();

    public WebApplicationFactory<Program> CreateFactory(string connectionString) =>
        _baseFactory.WithWebHostBuilder(builder =>
            builder.UseSetting("ConnectionStrings:Default", connectionString));

    public async ValueTask InitializeAsync()
    {
        await _database.StartAsync(TestContext.Current.CancellationToken);
        _factory = CreateFactory(_database.GetConnectionString());
    }

    public async ValueTask DisposeAsync()
    {
        await _baseFactory.DisposeAsync();
        await _database.DisposeAsync();
    }
}
