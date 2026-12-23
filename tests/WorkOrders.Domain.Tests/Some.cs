namespace WorkOrders.Domain.Tests;

/// <summary>Valid sample objects, so each test names only what it is about.</summary>
internal static class Some
{
    public static readonly DateTimeOffset Now = new(2026, 3, 10, 9, 0, 0, TimeSpan.Zero);

    public static User Manager() => new(Guid.CreateVersion7(), "Maria Keller", Role.Manager, isActive: true);

    public static User Technician(bool isActive = true) =>
        new(Guid.CreateVersion7(), "Jonas Weber", Role.Technician, isActive);

    public static Customer Customer() =>
        new("Cafe Lindenhof", "030 5550 142", "office@lindenhof.example.com", "Lindenweg 4, Berlin");

    public static WorkOrder Order(User manager) => Order(manager, new DateOnly(2026, 3, 20));

    public static WorkOrder Order(User manager, DateOnly? dueDate) =>
        WorkOrder.Create(
            Customer(), "Coffee machine shows error 8", null, "Coffee machine", Priority.Normal, dueDate,
            manager, Now).Value;
}
