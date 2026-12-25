namespace WorkOrders.Domain.Tests.StatusRules;

/// <summary>
/// An open order is due soon when its due date is today or tomorrow.
/// <see cref="WorkOrder.DueSoonOn"/> asks the database, and must give the same answer as
/// <see cref="WorkOrder.IsDueSoon"/> for every order.
/// </summary>
public sealed class DueSoonTests
{
    private static readonly DateOnly Today = new(2026, 3, 31);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void An_open_order_is_due_soon_today_and_tomorrow(int daysFromToday, bool expected)
    {
        var order = Some.Order(Some.Manager(), Today.AddDays(daysFromToday));

        Assert.Equal(expected, order.IsDueSoon(Today));
    }

    [Theory]
    [InlineData(WorkOrderStatus.Completed)]
    [InlineData(WorkOrderStatus.Closed)]
    [InlineData(WorkOrderStatus.Cancelled)]
    public void An_order_that_is_not_open_is_never_due_soon(WorkOrderStatus status)
    {
        var order = Scenario.In(status).Order;

        Assert.False(order.IsDueSoon(order.DueDate!.Value));
    }

    [Fact]
    public void An_order_without_a_due_date_is_never_due_soon()
    {
        var order = Some.Order(Some.Manager(), dueDate: null);

        Assert.False(order.IsDueSoon(Today));
        Assert.False(WorkOrder.DueSoonOn(Today).Compile()(order));
    }

    public static TheoryData<WorkOrderStatus, int> StatusesAndDays =>
        new MatrixTheoryData<WorkOrderStatus, int>(Enum.GetValues<WorkOrderStatus>(), [-2, -1, 0, 1]);

    [Theory]
    [MemberData(nameof(StatusesAndDays))]
    public void The_filter_agrees_with_the_order(WorkOrderStatus status, int daysAfterTheDueDate)
    {
        var order = Scenario.In(status).Order;
        var today = order.DueDate!.Value.AddDays(daysAfterTheDueDate);

        var filter = WorkOrder.DueSoonOn(today).Compile();

        Assert.Equal(order.IsDueSoon(today), filter(order));
    }
}
