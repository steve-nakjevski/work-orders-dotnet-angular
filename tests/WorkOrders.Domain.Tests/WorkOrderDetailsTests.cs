using WorkOrders.Domain.Tests.StatusRules;

namespace WorkOrders.Domain.Tests;

public sealed class WorkOrderDetailsTests
{
    private static readonly DateOnly NewDueDate = new(2026, 4, 2);

    [Fact]
    public void Edit_changes_the_details_and_raises_the_version()
    {
        var scenario = Scenario.In(WorkOrderStatus.InProgress);
        var order = scenario.Order;
        var before = Snapshot.Of(order);

        var result = order.EditDetails(
            "Fridge is too warm", "Shows 12 degrees", "Fridge", Priority.Urgent, NewDueDate, scenario.Manager);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal("Fridge is too warm", order.Title);
        Assert.Equal("Shows 12 degrees", order.Description);
        Assert.Equal("Fridge", order.Appliance);
        Assert.Equal(Priority.Urgent, order.Priority);
        Assert.Equal(NewDueDate, order.DueDate);
        Assert.Equal(before.Version + 1, order.Version);
        Assert.Equal(before.HistoryRows, order.History.Count);
    }

    [Fact]
    public void Saving_the_same_details_again_succeeds_without_a_new_version()
    {
        var scenario = Scenario.In(WorkOrderStatus.InProgress);
        var order = scenario.Order;
        var before = Snapshot.Of(order);

        var result = order.EditDetails(
            order.Title, order.Description, order.Appliance, order.Priority, order.DueDate, scenario.Manager);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(before, Snapshot.Of(order));
    }

    [Theory]
    [MemberData(nameof(AllowedActionsTests.EveryStatusAndActor), MemberType = typeof(AllowedActionsTests))]
    public void Edit_follows_the_specification(WorkOrderStatus status, Actor actor)
    {
        var scenario = Scenario.In(status);
        var order = scenario.Order;
        var before = Snapshot.Of(order);

        var result = order.EditDetails("Fridge is too warm", null, "Fridge", Priority.Low, null, scenario.User(actor));

        if (Expected.Allows(status, actor, WorkOrderAction.Edit))
        {
            Assert.True(result.IsSuccess, result.Error?.Code);
        }
        else
        {
            Assert.Equal(Expected.Refusal(actor, WorkOrderAction.Edit), result.Error);
            Assert.Equal(before, Snapshot.Of(order));
            Assert.NotEqual("Fridge is too warm", order.Title);
        }
    }

    [Fact]
    public void The_customer_can_be_changed_while_the_order_is_new()
    {
        var scenario = Scenario.In(WorkOrderStatus.New);
        var order = scenario.Order;
        var customer = Some.Customer();
        var before = Snapshot.Of(order);

        var result = order.ChangeCustomer(customer, scenario.Manager);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(customer.Id, order.CustomerId);
        Assert.Equal(before.Version + 1, order.Version);
        Assert.Equal(before.HistoryRows, order.History.Count);
    }

    [Theory]
    [InlineData(WorkOrderStatus.Assigned)]
    [InlineData(WorkOrderStatus.InProgress)]
    [InlineData(WorkOrderStatus.WaitingForParts)]
    [InlineData(WorkOrderStatus.Completed)]
    [InlineData(WorkOrderStatus.Closed)]
    [InlineData(WorkOrderStatus.Cancelled)]
    public void The_customer_is_locked_once_the_order_is_not_new(WorkOrderStatus status)
    {
        var scenario = Scenario.In(status);
        var order = scenario.Order;
        var customerBefore = order.CustomerId;
        var before = Snapshot.Of(order);

        var result = order.ChangeCustomer(Some.Customer(), scenario.Manager);

        Assert.Equal("work_order.customer_locked", result.Error?.Code);
        Assert.Equal(customerBefore, order.CustomerId);
        Assert.Equal(before, Snapshot.Of(order));
    }

    [Theory]
    [InlineData(WorkOrderStatus.New)]
    [InlineData(WorkOrderStatus.InProgress)]
    public void Sending_the_same_customer_again_succeeds_and_changes_nothing(WorkOrderStatus status)
    {
        var customer = Some.Customer();
        var scenario = Scenario.In(WorkOrderStatus.New);
        scenario.Order.ChangeCustomer(customer, scenario.Manager);
        scenario.MoveTo(status);
        var before = Snapshot.Of(scenario.Order);

        var result = scenario.Order.ChangeCustomer(customer, scenario.Manager);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(before, Snapshot.Of(scenario.Order));
    }

    [Fact]
    public void The_customer_cant_be_changed_to_an_archived_one()
    {
        var scenario = Scenario.In(WorkOrderStatus.New);
        var archived = Some.Customer();
        archived.Archive();
        var before = Snapshot.Of(scenario.Order);

        var result = scenario.Order.ChangeCustomer(archived, scenario.Manager);

        Assert.Equal("work_order.customer_archived", result.Error?.Code);
        Assert.Equal(before, Snapshot.Of(scenario.Order));
    }

    [Fact]
    public void A_technician_cant_change_the_customer()
    {
        var scenario = Scenario.In(WorkOrderStatus.Assigned);

        var result = scenario.Order.ChangeCustomer(Some.Customer(), scenario.Technician);

        Assert.Equal("work_order.role_not_allowed", result.Error?.Code);
    }
}
