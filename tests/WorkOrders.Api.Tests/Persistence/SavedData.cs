using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Domain;
using WorkOrders.Infrastructure.Persistence;

namespace WorkOrders.Api.Tests.Persistence;

/// <summary>A manager, a technician and a customer that are already in the database.</summary>
internal sealed record SavedData(User Manager, User Technician, Customer Customer)
{
    public static readonly DateTimeOffset Now = new(2026, 3, 10, 9, 0, 0, TimeSpan.Zero);

    public static async Task<SavedData> CreateAsync(ApiFixture fixture, CancellationToken cancellationToken)
    {
        var data = new SavedData(
            new User(Guid.CreateVersion7(), "Maria Keller", Role.Manager, isActive: true),
            new User(Guid.CreateVersion7(), "Jonas Weber", Role.Technician, isActive: true),
            new Customer("Cafe Lindenhof", "030 5550 142", "office@lindenhof.example.com", "Lindenweg 4, Berlin"));

        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.DomainUsers.AddRange(data.Manager, data.Technician);
        db.Customers.Add(data.Customer);
        await db.SaveChangesAsync(cancellationToken);

        return data;
    }

    public WorkOrder NewOrder(string title = "Coffee machine shows error 8") =>
        WorkOrder.Create(
            Customer, title, "It stops after the first cup.", "Coffee machine", Priority.High,
            new DateOnly(2026, 3, 20), Manager, Now).Value;

    /// <summary>An order in progress, where lines can be added.</summary>
    public WorkOrder OrderInProgress()
    {
        var order = NewOrder();
        Assert.True(order.Assign(Technician, Manager, Now).IsSuccess);
        Assert.True(order.ChangeStatus(StatusAction.Start, null, Technician, Now).IsSuccess);
        return order;
    }
}
