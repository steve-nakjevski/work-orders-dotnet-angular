using static WorkOrders.Domain.WorkOrderStatus;

namespace WorkOrders.Domain.Tests.StatusRules;

public sealed class AssignmentTests
{
    [Fact]
    public void Assign_moves_a_new_order_to_assigned_and_writes_one_history_row()
    {
        var scenario = Scenario.In(New);
        var order = scenario.Order;
        var before = Snapshot.Of(order);

        var result = order.Assign(scenario.Technician, scenario.Manager, Scenario.Later);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(Assigned, order.Status);
        Assert.Equal(scenario.Technician.Id, order.AssignedTechnicianId);
        Assert.Equal(before.Version + 1, order.Version);
        Assert.Equal(before.HistoryRows + 1, order.History.Count);
        var row = order.History[^1];
        Assert.Equal(HistoryAction.Assign, row.Action);
        Assert.Equal(New, row.FromStatus);
        Assert.Equal(Assigned, row.ToStatus);
        Assert.Null(row.FromTechnicianId);
        Assert.Equal(scenario.Technician.Id, row.ToTechnicianId);
        Assert.Null(row.Comment);
        Assert.Equal(scenario.Manager.Id, row.ChangedBy);
        Assert.Equal(Scenario.Later, row.ChangedAt);
    }

    [Theory]
    [InlineData(New)]
    [InlineData(Assigned)]
    [InlineData(InProgress)]
    [InlineData(WaitingForParts)]
    public void Assigning_to_an_inactive_technician_is_rejected(WorkOrderStatus status)
    {
        var scenario = Scenario.In(status);
        var before = Snapshot.Of(scenario.Order);

        var result = scenario.Order.Assign(Some.Technician(isActive: false), scenario.Manager, Scenario.Later);

        Assert.Equal("work_order.technician_not_available", result.Error?.Code);
        Assert.Equal(before, Snapshot.Of(scenario.Order));
    }

    [Theory]
    [InlineData(New)]
    [InlineData(Assigned)]
    public void Assigning_to_a_manager_is_rejected(WorkOrderStatus status)
    {
        var scenario = Scenario.In(status);
        var before = Snapshot.Of(scenario.Order);

        var result = scenario.Order.Assign(Some.Manager(), scenario.Manager, Scenario.Later);

        Assert.Equal("work_order.technician_not_available", result.Error?.Code);
        Assert.Equal(before, Snapshot.Of(scenario.Order));
    }

    [Theory]
    [InlineData(Assigned)]
    [InlineData(InProgress)]
    [InlineData(WaitingForParts)]
    public void Reassign_changes_the_technician_and_keeps_the_status(WorkOrderStatus status)
    {
        var scenario = Scenario.In(status);
        var order = scenario.Order;
        var before = Snapshot.Of(order);

        var result = order.Assign(scenario.OtherTechnician, scenario.Manager, Scenario.Later);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(status, order.Status);
        Assert.Equal(scenario.OtherTechnician.Id, order.AssignedTechnicianId);
        Assert.Equal(before.Version + 1, order.Version);
        Assert.Equal(before.HistoryRows + 1, order.History.Count);
        var row = order.History[^1];
        Assert.Equal(HistoryAction.Reassign, row.Action);
        Assert.Null(row.FromStatus);
        Assert.Null(row.ToStatus);
        Assert.Equal(scenario.Technician.Id, row.FromTechnicianId);
        Assert.Equal(scenario.OtherTechnician.Id, row.ToTechnicianId);
        Assert.Equal(scenario.Manager.Id, row.ChangedBy);
        Assert.Equal(Scenario.Later, row.ChangedAt);
    }

    [Theory]
    [InlineData(Assigned)]
    [InlineData(InProgress)]
    [InlineData(WaitingForParts)]
    public void Reassign_to_the_same_technician_succeeds_without_a_new_version_or_history_row(
        WorkOrderStatus status)
    {
        var scenario = Scenario.In(status);
        var before = Snapshot.Of(scenario.Order);

        var result = scenario.Order.Assign(scenario.Technician, scenario.Manager, Scenario.Later);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(before, Snapshot.Of(scenario.Order));
    }

    [Fact]
    public void Reassign_to_the_same_technician_succeeds_even_when_that_technician_is_no_longer_active()
    {
        var scenario = Scenario.In(InProgress);
        var sameButInactive = new User(scenario.Technician.Id, "Jonas Weber", Role.Technician, isActive: false);
        var before = Snapshot.Of(scenario.Order);

        var result = scenario.Order.Assign(sameButInactive, scenario.Manager, Scenario.Later);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(before, Snapshot.Of(scenario.Order));
    }

    [Theory]
    [InlineData(Completed)]
    [InlineData(Closed)]
    [InlineData(Cancelled)]
    public void The_technician_cant_be_changed_after_the_work_is_done(WorkOrderStatus status)
    {
        var scenario = Scenario.In(status);
        var before = Snapshot.Of(scenario.Order);

        var result = scenario.Order.Assign(scenario.OtherTechnician, scenario.Manager, Scenario.Later);

        Assert.Equal("work_order.action_not_allowed", result.Error?.Code);
        Assert.Equal(before, Snapshot.Of(scenario.Order));
    }

    [Fact]
    public void Unassign_moves_an_assigned_order_back_to_new_and_writes_one_history_row()
    {
        var scenario = Scenario.In(Assigned);
        var order = scenario.Order;
        var before = Snapshot.Of(order);

        var result = order.Unassign(scenario.Manager, Scenario.Later);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(New, order.Status);
        Assert.Null(order.AssignedTechnicianId);
        Assert.Equal(before.Version + 1, order.Version);
        Assert.Equal(before.HistoryRows + 1, order.History.Count);
        var row = order.History[^1];
        Assert.Equal(HistoryAction.Unassign, row.Action);
        Assert.Equal(Assigned, row.FromStatus);
        Assert.Equal(New, row.ToStatus);
        Assert.Equal(scenario.Technician.Id, row.FromTechnicianId);
        Assert.Null(row.ToTechnicianId);
        Assert.Equal(scenario.Manager.Id, row.ChangedBy);
        Assert.Equal(Scenario.Later, row.ChangedAt);
    }

    [Theory]
    [InlineData(New)]
    [InlineData(InProgress)]
    [InlineData(WaitingForParts)]
    [InlineData(Completed)]
    [InlineData(Closed)]
    [InlineData(Cancelled)]
    public void Unassign_is_rejected_unless_the_order_is_assigned(WorkOrderStatus status)
    {
        var scenario = Scenario.In(status);
        var before = Snapshot.Of(scenario.Order);

        var result = scenario.Order.Unassign(scenario.Manager, Scenario.Later);

        Assert.Equal("work_order.action_not_allowed", result.Error?.Code);
        Assert.Equal(before, Snapshot.Of(scenario.Order));
    }

    public static TheoryData<WorkOrderStatus, Actor> EveryStatusAndTechnician()
    {
        var data = new TheoryData<WorkOrderStatus, Actor>();
        foreach (var status in Expected.Statuses)
        {
            data.Add(status, Actor.AssignedTechnician);
            data.Add(status, Actor.OtherTechnician);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EveryStatusAndTechnician))]
    public void A_technician_can_never_assign(WorkOrderStatus status, Actor actor)
    {
        var scenario = Scenario.In(status);
        var before = Snapshot.Of(scenario.Order);

        var result = scenario.Order.Assign(scenario.OtherTechnician, scenario.User(actor), Scenario.Later);

        Assert.Equal("work_order.role_not_allowed", result.Error?.Code);
        Assert.Equal(before, Snapshot.Of(scenario.Order));
    }

    [Theory]
    [MemberData(nameof(EveryStatusAndTechnician))]
    public void A_technician_can_never_unassign(WorkOrderStatus status, Actor actor)
    {
        var scenario = Scenario.In(status);
        var before = Snapshot.Of(scenario.Order);

        var result = scenario.Order.Unassign(scenario.User(actor), Scenario.Later);

        Assert.Equal("work_order.role_not_allowed", result.Error?.Code);
        Assert.Equal(before, Snapshot.Of(scenario.Order));
    }
}
