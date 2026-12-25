namespace WorkOrders.Domain.Tests;

public sealed class WorkOrderCreateTests
{
    private static readonly DateOnly DueDate = new(2026, 3, 20);

    [Fact]
    public void Create_returns_a_new_unassigned_order_with_version_1()
    {
        var manager = Some.Manager();
        var customer = Some.Customer();

        var result = WorkOrder.Create(
            customer, "Washing machine leaks", "Water under the door", "Washing machine", Priority.High, DueDate,
            manager, Some.Now);

        Assert.True(result.IsSuccess);
        var order = result.Value;
        Assert.Equal(WorkOrderStatus.New, order.Status);
        Assert.Equal(customer.Id, order.CustomerId);
        Assert.Equal("Washing machine leaks", order.Title);
        Assert.Equal("Water under the door", order.Description);
        Assert.Equal("Washing machine", order.Appliance);
        Assert.Equal(Priority.High, order.Priority);
        Assert.Equal(DueDate, order.DueDate);
        Assert.Null(order.AssignedTechnicianId);
        Assert.Null(order.CompletedAt);
        Assert.Equal(Some.Now, order.CreatedAt);
        Assert.Equal(manager.Id, order.CreatedBy);
        Assert.Equal(1, order.Version);
        Assert.Empty(order.Lines);
    }

    [Fact]
    public void Create_writes_one_history_row()
    {
        var manager = Some.Manager();

        var order = Some.Order(manager);

        var row = Assert.Single(order.History);
        Assert.Equal(HistoryAction.Create, row.Action);
        Assert.Null(row.FromStatus);
        Assert.Equal(WorkOrderStatus.New, row.ToStatus);
        Assert.Null(row.FromTechnicianId);
        Assert.Null(row.ToTechnicianId);
        Assert.Null(row.Comment);
        Assert.Equal(manager.Id, row.ChangedBy);
        Assert.Equal(Some.Now, row.ChangedAt);
    }

    [Fact]
    public void Create_is_rejected_for_an_archived_customer()
    {
        var customer = Some.Customer();
        customer.Archive();

        var result = WorkOrder.Create(
            customer, "Printer jams", null, "Printer", Priority.Normal, null, Some.Manager(), Some.Now);

        Assert.Equal(WorkOrderErrors.CustomerArchived, result.Error);
    }

    [Fact]
    public void Create_is_rejected_for_a_technician()
    {
        var result = WorkOrder.Create(
            Some.Customer(), "Printer jams", null, "Printer", Priority.Normal, null, Some.Technician(), Some.Now);

        Assert.Equal(WorkOrderErrors.RoleNotAllowed, result.Error);
    }

    [Fact]
    public void A_new_order_is_open()
    {
        var order = Some.Order(Some.Manager());

        Assert.True(order.IsOpen);
    }

    [Fact]
    public void An_open_order_is_overdue_when_the_due_date_is_before_today()
    {
        var order = Some.Order(Some.Manager(), DueDate);

        Assert.True(order.IsOverdue(DueDate.AddDays(1)));
    }

    [Fact]
    public void An_order_is_not_overdue_on_its_due_date()
    {
        var order = Some.Order(Some.Manager(), DueDate);

        Assert.False(order.IsOverdue(DueDate));
    }

    [Fact]
    public void An_order_without_a_due_date_is_never_overdue()
    {
        var order = Some.Order(Some.Manager(), dueDate: null);

        Assert.False(order.IsOverdue(DueDate.AddYears(1)));
    }

    [Theory]
    [InlineData("2026-03-19", true)]
    [InlineData("2026-03-20", true)]
    [InlineData("2026-03-21", false)]
    public void An_order_was_on_time_when_it_was_completed_by_its_due_date(string completedOn, bool onTime)
    {
        Assert.Equal(onTime, WorkOrder.WasOnTime(DueDate, DateOnly.Parse(completedOn)));
    }
}
