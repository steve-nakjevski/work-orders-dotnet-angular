using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Infrastructure.Seeding;

namespace WorkOrders.Infrastructure.Persistence;

public static class DatabaseSetup
{
    public static async Task ApplyMigrationsAsync(this IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync(cancellationToken);
    }

    /// <summary>Adds the sample data when the database has no users yet.</summary>
    public static async Task SeedSampleDataAsync(
        this IServiceProvider services, string environmentName, CancellationToken cancellationToken)
    {
        // The sample logins share one known password, so they must never reach a real installation.
        if (environmentName is not ("Development" or "Demo"))
        {
            throw new InvalidOperationException("Sample data is only for the Development and Demo environments.");
        }

        await using var scope = services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<SampleDataSeeder>().SeedAsync(cancellationToken);
    }
}
