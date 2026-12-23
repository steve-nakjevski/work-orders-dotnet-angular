using static WorkOrders.Domain.WorkOrderAction;
using static WorkOrders.Domain.WorkOrderStatus;

namespace WorkOrders.Domain.Tests.StatusRules;

public sealed class StatusChangeTests
{
    private const string Comment = "The customer asked for it";

    [Theory]
    [InlineData(Assigned, Start, InProgress, Actor.Manager)]
    [InlineData(Assigned, Start, InProgress, Actor.AssignedTechnician)]
    [InlineData(InProgress, WaitForParts, WaitingForParts, Actor.Manager)]
    [InlineData(InProgress, WaitForParts, WaitingForParts, Actor.AssignedTechnician)]
    [InlineData(WaitingForParts, Resume, InProgress, Actor.Manager)]
    [InlineData(WaitingForParts, Resume, InProgress, Actor.AssignedTechnician)]
    [InlineData(InProgress, Complete, Completed, Actor.Manager)]
    [InlineData(InProgress, Complete, Completed, Actor.AssignedTechnician)]
    [InlineData(Completed, Reopen, InProgress, Actor.Manager)]
    [InlineData(Completed, Close, Closed, Actor.Manager)]
    [InlineData(New, Cancel, Cancelled, Actor.Manager)]
    [InlineData(Assigned, Cancel, Cancelled, Actor.Manager)]
    [InlineData(InProgress, Cancel, Cancelled, Actor.Manager)]
    [InlineData(WaitingForParts, Cancel, Cancelled, Actor.Manager)]
    public void An_allowed_change_sets_the_status_and_writes_one_history_row(
        WorkOrderStatus from, WorkOrderAction action, WorkOrderStatus to, Actor actor)
    {
        var scenario = Scenario.In(from);
        var order = scenario.Order;
        var user = scenario.User(actor);
        if (action == Complete)
        {
            scenario.AddLabour();
        }

        var comment = action is WaitForParts or Reopen or Cancel ? Comment : null;
        var before = Snapshot.Of(order);

        var result = order.ChangeStatus(action, comment, user, Scenario.Later);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(to, order.Status);
        Assert.Equal(before.AssignedTechnicianId, order.AssignedTechnicianId);
        Assert.Equal(before.Version + 1, order.Version);
        Assert.Equal(before.HistoryRows + 1, order.History.Count);
        var row = order.History[^1];
        Assert.Equal(action.ToString(), row.Action.ToString());
        Assert.Equal(from, row.FromStatus);
        Assert.Equal(to, row.ToStatus);
        Assert.Null(row.FromTechnicianId);
        Assert.Null(row.ToTechnicianId);
        Assert.Equal(comment, row.Comment);
        Assert.Equal(user.Id, row.ChangedBy);
        Assert.Equal(Scenario.Later, row.ChangedAt);
    }

    public static TheoryData<WorkOrderStatus, Actor, WorkOrderAction> EveryChangeTheSpecificationDoesNotAllow()
    {
        var data = new TheoryData<WorkOrderStatus, Actor, WorkOrderAction>();
        foreach (var status in Expected.Statuses)
        {
            foreach (var actor in Expected.Actors)
            {
                foreach (var action in Expected.StatusActions.Where(a => !Expected.Allows(status, actor, a)))
                {
                    data.Add(status, actor, action);
                }
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EveryChangeTheSpecificationDoesNotAllow))]
    public void Any_other_change_is_rejected_and_changes_nothing(
        WorkOrderStatus status, Actor actor, WorkOrderAction action)
    {
        var scenario = Scenario.In(status);
        var order = scenario.Order;
        var before = Snapshot.Of(order);

        var result = order.ChangeStatus(action, Comment, scenario.User(actor), Scenario.Later);

        Assert.Equal(Expected.Refusal(actor, action), result.Error);
        Assert.Equal(before, Snapshot.Of(order));
    }

    [Fact]
    public void A_technician_closing_an_order_gets_role_not_allowed()
    {
        var scenario = Scenario.In(Completed);

        var result = scenario.Order.ChangeStatus(Close, null, scenario.Technician, Scenario.Later);

        Assert.Equal("work_order.role_not_allowed", result.Error?.Code);
    }

    [Fact]
    public void The_role_is_checked_before_the_status()
    {
        var scenario = Scenario.In(Closed);

        var result = scenario.Order.ChangeStatus(Reopen, Comment, scenario.Technician, Scenario.Later);

        Assert.Equal("work_order.role_not_allowed", result.Error?.Code);
    }

    [Fact]
    public void A_manager_starting_a_new_order_gets_action_not_allowed()
    {
        var scenario = Scenario.In(New);

        var result = scenario.Order.ChangeStatus(Start, null, scenario.Manager, Scenario.Later);

        Assert.Equal("work_order.action_not_allowed", result.Error?.Code);
    }

    [Fact]
    public void A_technician_starting_someone_elses_order_gets_action_not_allowed()
    {
        var scenario = Scenario.In(Assigned);

        var result = scenario.Order.ChangeStatus(Start, null, scenario.OtherTechnician, Scenario.Later);

        Assert.Equal("work_order.action_not_allowed", result.Error?.Code);
    }

    [Theory]
    [InlineData(Closed)]
    [InlineData(Cancelled)]
    public void A_final_order_accepts_no_status_change(WorkOrderStatus final)
    {
        foreach (var action in Expected.StatusActions)
        {
            var scenario = Scenario.In(final);

            var result = scenario.Order.ChangeStatus(action, Comment, scenario.Manager, Scenario.Later);

            Assert.Equal(WorkOrderErrors.ActionNotAllowed, result.Error);
            Assert.Equal(final, scenario.Order.Status);
        }
    }

    public static TheoryData<WorkOrderStatus, WorkOrderAction, string?> CommentActionsWithoutAComment()
    {
        var data = new TheoryData<WorkOrderStatus, WorkOrderAction, string?>();
        foreach (var comment in new[] { null, "", "   ", " \t\n" })
        {
            data.Add(InProgress, WaitForParts, comment);
            data.Add(Completed, Reopen, comment);
            data.Add(New, Cancel, comment);
            data.Add(WaitingForParts, Cancel, comment);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(CommentActionsWithoutAComment))]
    public void A_missing_or_blank_comment_is_rejected(WorkOrderStatus status, WorkOrderAction action, string? comment)
    {
        var scenario = Scenario.In(status);
        var order = scenario.Order;
        var before = Snapshot.Of(order);

        var result = order.ChangeStatus(action, comment, scenario.Manager, Scenario.Later);

        Assert.Equal("work_order.comment_required", result.Error?.Code);
        Assert.Equal(before, Snapshot.Of(order));
    }

    [Fact]
    public void Complete_without_any_line_is_rejected()
    {
        var scenario = Scenario.In(InProgress);
        var before = Snapshot.Of(scenario.Order);

        var result = scenario.Order.ChangeStatus(Complete, null, scenario.Technician, Scenario.Later);

        Assert.Equal("work_order.labour_required", result.Error?.Code);
        Assert.Equal(before, Snapshot.Of(scenario.Order));
    }

    [Fact]
    public void Complete_with_only_a_part_line_is_rejected()
    {
        var scenario = Scenario.In(InProgress);
        scenario.AddPart();

        var result = scenario.Order.ChangeStatus(Complete, null, scenario.Manager, Scenario.Later);

        Assert.Equal("work_order.labour_required", result.Error?.Code);
        Assert.Equal(InProgress, scenario.Order.Status);
    }

    [Fact]
    public void Complete_sets_the_completed_date()
    {
        var scenario = Scenario.In(InProgress);
        scenario.AddLabour();

        scenario.Order.ChangeStatus(Complete, null, scenario.Technician, Scenario.Later);

        Assert.Equal(Scenario.Later, scenario.Order.CompletedAt);
    }

    [Fact]
    public void Close_keeps_the_completed_date()
    {
        var scenario = Scenario.In(Completed);
        var completedAt = scenario.Order.CompletedAt;

        scenario.Order.ChangeStatus(Close, null, scenario.Manager, Scenario.Later);

        Assert.NotNull(completedAt);
        Assert.Equal(completedAt, scenario.Order.CompletedAt);
    }

    [Fact]
    public void Reopen_clears_the_completed_date()
    {
        var scenario = Scenario.In(Completed);

        scenario.Order.ChangeStatus(Reopen, Comment, scenario.Manager, Scenario.Later);

        Assert.Null(scenario.Order.CompletedAt);
    }

    /// <summary>
    /// ChangeStatus must not become a second door for actions that have their own method.
    /// Each case uses a status where the manager may do the action.
    /// </summary>
    [Theory]
    [InlineData(New, Edit)]
    [InlineData(New, ChangeCustomer)]
    [InlineData(New, Assign)]
    [InlineData(Assigned, Reassign)]
    [InlineData(Assigned, Unassign)]
    [InlineData(New, AddNote)]
    [InlineData(InProgress, EditLines)]
    public void An_action_that_is_not_a_status_change_is_rejected(WorkOrderStatus status, WorkOrderAction action)
    {
        var scenario = Scenario.In(status);
        var before = Snapshot.Of(scenario.Order);

        var result = scenario.Order.ChangeStatus(action, Comment, scenario.Manager, Scenario.Later);

        Assert.Equal(WorkOrderErrors.ActionNotAllowed, result.Error);
        Assert.Equal(before, Snapshot.Of(scenario.Order));
    }

    [Theory]
    [InlineData(New, true)]
    [InlineData(Assigned, true)]
    [InlineData(InProgress, true)]
    [InlineData(WaitingForParts, true)]
    [InlineData(Completed, false)]
    [InlineData(Closed, false)]
    [InlineData(Cancelled, false)]
    public void Only_open_orders_can_be_overdue(WorkOrderStatus status, bool open)
    {
        var order = Scenario.In(status).Order;
        var longAfterTheDueDate = order.DueDate!.Value.AddYears(1);

        Assert.Equal(open, order.IsOpen);
        Assert.Equal(open, order.IsOverdue(longAfterTheDueDate));
    }
}
