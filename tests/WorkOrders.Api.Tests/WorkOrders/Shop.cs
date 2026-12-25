using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Application;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.WorkOrders;

/// <summary>
/// A manager, a technician and a customer that belong to one test, and orders for them.
/// All tests share one database, so a test asks the list for the orders of its own customer.
/// </summary>
internal sealed class Shop(ApiFixture fixture, TestLogin manager, TestLogin technician, Customer customer)
{
    public static readonly DateTimeOffset Now = new(2026, 3, 10, 9, 0, 0, TimeSpan.Zero);

    public TestLogin Manager { get; } = manager;

    public TestLogin Technician { get; } = technician;

    public Customer Customer { get; } = customer;

    /// <summary>The list of this test's orders.</summary>
    public string ListUrl => $"/api/work-orders?customerId={Customer.Id}";

    public static async Task<Shop> OpenAsync(ApiFixture fixture, string customerName = "Cafe Lindenhof")
    {
        var customer = new Customer(customerName, "030 5550 142", "office@lindenhof.example.com", "Lindenweg 4, Berlin");
        await fixture.SaveAsync(customer);

        return new Shop(
            fixture,
            await TestLogin.CreateAsync(fixture, Role.Manager, displayName: "Maria Keller"),
            await TestLogin.CreateAsync(fixture, Role.Technician, displayName: "Jonas Weber"),
            customer);
    }

    public Task<HttpClient> ManagerClientAsync() => fixture.CreateClientAsync(Manager);

    public Task<HttpClient> TechnicianClientAsync() => fixture.CreateClientAsync(Technician);

    public Task<TestLogin> AnotherTechnicianAsync(string displayName = "Lena Brandt") =>
        TestLogin.CreateAsync(fixture, Role.Technician, displayName: displayName);

    /// <summary>Today at the company, as the API sees it.</summary>
    public DateOnly Today()
    {
        using var scope = fixture.CreateScope();
        return scope.ServiceProvider.GetRequiredService<CompanyTime>().Today;
    }

    /// <summary>A New order that is not saved yet.</summary>
    public WorkOrder Order(
        string title = "Coffee machine shows error 8",
        Priority priority = Priority.Normal,
        DateOnly? dueDate = null,
        DateTimeOffset? createdAt = null,
        Customer? customer = null) =>
        WorkOrder.Create(
            customer ?? Customer, title, "It stops after the first cup.", "Coffee machine", priority, dueDate,
            Manager.User, createdAt ?? Now).Value;

    /// <summary>
    /// An order taken to a status through its own methods, not saved yet.
    /// Everything before the completion happens at <paramref name="createdAt"/>.
    /// </summary>
    public WorkOrder OrderIn(
        WorkOrderStatus status,
        TestLogin? technician = null,
        DateOnly? dueDate = null,
        DateTimeOffset? completedAt = null,
        DateTimeOffset? createdAt = null)
    {
        var created = createdAt ?? Now;
        var order = Order(dueDate: dueDate, createdAt: created);
        var assignee = (technician ?? Technician).User;
        var manager = Manager.User;

        if (status is WorkOrderStatus.New)
        {
            return order;
        }

        if (status is WorkOrderStatus.Cancelled)
        {
            Must(order.ChangeStatus(StatusAction.Cancel, "The customer bought a new machine", manager, created));
            return order;
        }

        Must(order.Assign(assignee, manager, created));
        if (status is WorkOrderStatus.Assigned)
        {
            return order;
        }

        Must(order.ChangeStatus(StatusAction.Start, null, assignee, created));
        if (status is WorkOrderStatus.InProgress)
        {
            return order;
        }

        if (status is WorkOrderStatus.WaitingForParts)
        {
            Must(order.ChangeStatus(StatusAction.WaitForParts, "The pump is ordered", assignee, created));
            return order;
        }

        Must(order.AddLine(LineKind.Labour, "Replaced the pump", 1.5m, 48m, assignee));
        Must(order.ChangeStatus(StatusAction.Complete, null, assignee, completedAt ?? created));
        if (status is WorkOrderStatus.Closed)
        {
            Must(order.ChangeStatus(StatusAction.Close, null, manager, completedAt ?? created));
        }

        return order;
    }

    /// <summary>
    /// Saves one entity at a time. The database hands out the order numbers, and one save
    /// for all of them doesn't promise that they follow the order of the arguments.
    /// </summary>
    public async Task SaveAsync(params object[] entities)
    {
        foreach (var entity in entities)
        {
            await fixture.SaveAsync(entity);
        }
    }

    public static void Must(Result result) => Assert.True(result.IsSuccess, result.Error?.Code);
}
