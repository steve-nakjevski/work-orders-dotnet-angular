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

    [Theory]
    [InlineData("0", "seeded_zero")]
    [InlineData("-5", "seeded_negative")]
    public async Task The_app_does_not_start_with_less_than_one_order(string orders, string database)
    {
        var connectionString = await fixture.CreateDatabaseAsync(database);
        await using var factory = fixture.CreateFactory(connectionString, settings: ("SampleData:Orders", orders));

        var error = Assert.Throws<InvalidOperationException>(() => factory.Server);

        Assert.Equal($"The setting 'SampleData:Orders' is '{orders}'. Use a number of 1 or more.", error.Message);
    }

    /// <summary>A filled database gets no more orders, but a wrong setting should not wait there unseen.</summary>
    [Fact]
    public async Task The_app_does_not_start_with_less_than_one_order_when_the_database_is_filled()
    {
        var connectionString = await fixture.CreateDatabaseAsync("seeded_before");
        await using var first = fixture.CreateFactory(connectionString, settings: ("SampleData:Orders", "30"));
        _ = first.Server;
        await using var second = fixture.CreateFactory(connectionString, settings: ("SampleData:Orders", "0"));

        var error = Assert.Throws<InvalidOperationException>(() => second.Server);

        Assert.Contains("SampleData:Orders", error.Message);
    }
}
