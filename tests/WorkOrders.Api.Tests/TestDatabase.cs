using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Infrastructure.Persistence;

namespace WorkOrders.Api.Tests;

internal static class TestDatabase
{
    /// <summary>Puts customers, users or orders straight into the database, as the starting point of a test.</summary>
    public static async Task SaveAsync(this ApiFixture fixture, params object[] entities)
    {
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AddRange(entities);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// All tests share one database. A test puts this text into its names and searches for it,
    /// so it finds only its own rows.
    /// </summary>
    public static string NewToken() => Guid.NewGuid().ToString("N")[..12];
}
