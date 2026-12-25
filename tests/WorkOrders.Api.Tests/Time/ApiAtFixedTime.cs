using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Domain;
using WorkOrders.Infrastructure.Persistence;

namespace WorkOrders.Api.Tests.Time;

/// <summary>
/// An API on its own empty database with a clock that stands still. For tests that count all orders
/// or depend on the day, which the shared database and the real clock can't promise.
/// </summary>
internal sealed class ApiAtFixedTime(WebApplicationFactory<Program> factory) : IAsyncDisposable
{
    public static async Task<ApiAtFixedTime> StartAsync(
        ApiFixture fixture, string databaseName, DateTimeOffset now, string timeZone = "Europe/Berlin")
    {
        var connectionString = await fixture.CreateDatabaseAsync(databaseName);
        var factory = fixture
            .CreateFactory(
                connectionString,
                settings:
                [
                    ("Login:AttemptsPerMinute", "100000"),
                    ("SampleData:Enabled", "false"),
                    ("Company:TimeZone", timeZone),
                ])
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton<TimeProvider>(new FixedTime(now))));
        _ = factory.Server;

        return new ApiAtFixedTime(factory);
    }

    public HttpClient CreateClient() => factory.CreateClient();

    /// <summary>A scope of this API, for tests that go to its database directly.</summary>
    public AsyncServiceScope CreateScope() => factory.Services.CreateAsyncScope();

    public async Task<HttpClient> CreateClientAsync(TestLogin login)
    {
        var client = factory.CreateClient();
        await client.LoginAsync(login);
        return client;
    }

    public async Task<TestLogin> CreateLoginAsync(Role role, string displayName, bool isActive = true)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await TestLogin.CreateAsync(scope.ServiceProvider, role, isActive, displayName);
    }

    /// <summary>Saves one entity at a time, so the order numbers follow the order of the arguments.</summary>
    public async Task SaveAsync(params object[] entities)
    {
        foreach (var entity in entities)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Add(entity);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Saves many entities in one go, when their order doesn't matter.</summary>
    public async Task SaveTogetherAsync(object[] entities)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AddRange(entities);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    public ValueTask DisposeAsync() => factory.DisposeAsync();
}
