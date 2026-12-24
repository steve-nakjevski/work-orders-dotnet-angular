using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Domain;
using WorkOrders.Infrastructure.Persistence;

namespace WorkOrders.Api.Tests.Seeding;

/// <summary>The setting for more sample orders. More than one save is needed for this many.</summary>
public sealed class SampleDataSizeTests(ApiFixture fixture)
{
    private const int Orders = 2500;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_setting_gives_more_orders_of_the_same_kind()
    {
        var connectionString = await fixture.CreateDatabaseAsync("seeded_large");
        await using var factory = fixture.CreateFactory(
            connectionString, settings: ("SampleData:Orders", Orders.ToString()));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var orders = await db.WorkOrders
            .AsNoTracking()
            .Include(order => order.Lines)
            .Include(order => order.Notes)
            .Include(order => order.History)
            .OrderBy(order => order.Number)
            .ToListAsync(Cancellation);

        Assert.Equal(Enumerable.Range(1, Orders), orders.Select(order => order.Number));
        Assert.Equal(orders.Select(order => order.CreatedAt).Order(), orders.Select(order => order.CreatedAt));
        Assert.Equal(
            Enum.GetValues<WorkOrderStatus>(), orders.Select(order => order.Status).Distinct().Order());
        Assert.All(orders, order => Assert.NotEmpty(order.History));
        Assert.Contains(orders, order => order.Lines.Count > 0);
        Assert.Contains(orders, order => order.Notes.Count > 0);
        Assert.Equal(3, await db.Customers.CountAsync(customer => customer.IsArchived, Cancellation));
    }

    /// <summary>The seeder hands out the numbers itself, so the sequence has to go on after the last one.</summary>
    [Fact]
    public async Task The_next_order_gets_the_next_number()
    {
        var connectionString = await fixture.CreateDatabaseAsync("seeded_next_number");
        await using var factory = fixture.CreateFactory(connectionString);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var customer = await db.Customers.FirstAsync(one => !one.IsArchived, Cancellation);
        var manager = await db.DomainUsers.FirstAsync(user => user.Role == Role.Manager, Cancellation);

        var order = WorkOrder.Create(
            customer, "Oven does not heat", null, "Oven", Priority.Normal, null, manager, DateTimeOffset.UtcNow).Value;
        db.WorkOrders.Add(order);
        await db.SaveChangesAsync(Cancellation);

        Assert.Equal(301, order.Number);
    }
}
