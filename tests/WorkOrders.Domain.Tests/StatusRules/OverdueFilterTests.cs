namespace WorkOrders.Domain.Tests.StatusRules;

/// <summary>
/// The list filters overdue orders in the database, with <see cref="WorkOrder.OverdueOn"/>.
/// It must give the same answer as <see cref="WorkOrder.IsOverdue"/> for every order.
/// </summary>
public sealed class OverdueFilterTests
{
    public static TheoryData<WorkOrderStatus, int> StatusesAndDays
    {
        get
        {
            var data = new TheoryData<WorkOrderStatus, int>();
            foreach (var status in Enum.GetValues<WorkOrderStatus>())
            {
                foreach (var daysAfterTheDueDate in new[] { -1, 0, 1 })
                {
                    data.Add(status, daysAfterTheDueDate);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(StatusesAndDays))]
    public void The_filter_agrees_with_the_order(WorkOrderStatus status, int daysAfterTheDueDate)
    {
        var order = Scenario.In(status).Order;
        var today = order.DueDate!.Value.AddDays(daysAfterTheDueDate);

        var filter = WorkOrder.OverdueOn(today).Compile();

        Assert.Equal(order.IsOverdue(today), filter(order));
    }

    [Fact]
    public void The_filter_finds_an_open_order_the_day_after_its_due_date()
    {
        var order = Scenario.In(WorkOrderStatus.Assigned).Order;

        var filter = WorkOrder.OverdueOn(order.DueDate!.Value.AddDays(1)).Compile();

        Assert.True(filter(order));
    }

    [Fact]
    public void The_filter_leaves_out_an_order_without_a_due_date()
    {
        var order = Some.Order(Some.Manager(), dueDate: null);

        var filter = WorkOrder.OverdueOn(new DateOnly(2030, 1, 1)).Compile();

        Assert.False(filter(order));
    }
}
