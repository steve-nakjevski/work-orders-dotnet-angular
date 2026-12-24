using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Domain;
using WorkOrders.Infrastructure.Persistence;

namespace WorkOrders.Api.Tests.WorkOrders;

/// <summary>
/// Two people have the same order open. The second save must not overwrite the first one.
/// There are two ways to be second: with a version that is already old, and at the same moment.
/// </summary>
public sealed class StaleVersionTests(ApiFixture fixture)
{
    [Fact]
    public async Task An_old_version_returns_409_and_changes_nothing()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order();
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();
        using var first = await client.PutWithTokenAsync(
            Orders.UrlOf(order.Id), Orders.EditBody(order).With("title", "Saved by the first manager"));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        using var second = await client.PutWithTokenAsync(
            Orders.UrlOf(order.Id), Orders.EditBody(order).With("title", "Saved by the second manager"));

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("work_order.stale_version", await second.ReadCodeAsync());
        var saved = await fixture.SavedAsync(order.Id);
        Assert.Equal("Saved by the first manager", saved.Title);
        Assert.Equal(order.Version + 1, saved.Version);
    }

    /// <summary>
    /// Both requests read the order before either one saves, so both send the current version and pass
    /// the comparison. Only the database can stop the second one. This API saves someone else's change
    /// just before its own save, every time, so the test does not depend on luck with the timing.
    /// </summary>
    [Fact]
    public async Task A_save_at_the_same_moment_as_another_one_returns_409_and_changes_nothing()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order();
        await shop.SaveAsync(order);
        await using var factory = fixture
            .CreateFactory(
                fixture.ConnectionString,
                settings: [("Login:AttemptsPerMinute", "100000"), ("SampleData:Enabled", "false")])
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.ConfigureDbContext<AppDbContext>(options =>
                    options.AddInterceptors(new SomeoneElseSavesFirst(fixture.ConnectionString)))));
        using var client = factory.CreateClient();
        await client.LoginAsync(shop.Manager);

        using var response = await client.PutWithTokenAsync(
            Orders.UrlOf(order.Id), Orders.EditBody(order).With("title", "Saved a moment too late"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("work_order.stale_version", await response.ReadCodeAsync());
        var saved = await fixture.SavedAsync(order.Id);
        Assert.Equal(order.Title, saved.Title);
        Assert.Equal(order.Version + 1, saved.Version);
    }

    /// <summary>Raises the version of every loaded order from a second connection, just before the save.</summary>
    private sealed class SomeoneElseSavesFirst(string connectionString) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var orderIds = eventData.Context!.ChangeTracker.Entries<WorkOrder>().Select(entry => entry.Entity.Id).ToList();
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);
            foreach (var orderId in orderIds)
            {
                await using var command = new NpgsqlCommand(
                    "UPDATE work_orders SET version = version + 1 WHERE id = $1", connection);
                command.Parameters.AddWithValue(orderId);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }

            return result;
        }
    }
}
