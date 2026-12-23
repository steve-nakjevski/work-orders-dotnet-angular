using WorkOrders.Domain.Tests.StatusRules;

namespace WorkOrders.Domain.Tests;

public sealed class WorkOrderLinesTests
{
    [Fact]
    public void Adding_a_line_raises_the_version_and_writes_no_history()
    {
        var scenario = Scenario.In(WorkOrderStatus.InProgress);
        var order = scenario.Order;
        var before = Snapshot.Of(order);

        var result = order.AddLine(LineKind.Part, "Drain pump", 1m, 39.90m, scenario.Technician);

        Assert.True(result.IsSuccess, result.Error?.Code);
        var line = Assert.Single(order.Lines);
        Assert.Equal(LineKind.Part, line.Kind);
        Assert.Equal("Drain pump", line.Description);
        Assert.Equal(1m, line.Quantity);
        Assert.Equal(39.90m, line.UnitPrice);
        Assert.Equal(before.Version + 1, order.Version);
        Assert.Equal(before.HistoryRows, order.History.Count);
    }

    [Theory]
    [MemberData(nameof(AllowedActionsTests.EveryStatusAndActor), MemberType = typeof(AllowedActionsTests))]
    public void Adding_a_line_follows_the_specification(WorkOrderStatus status, Actor actor)
    {
        var scenario = Scenario.In(status);
        var order = scenario.Order;
        var before = Snapshot.Of(order);

        var result = order.AddLine(LineKind.Labour, "Checked the seal", 0.5m, 48m, scenario.User(actor));

        if (Expected.Allows(status, actor, WorkOrderAction.EditLines))
        {
            Assert.True(result.IsSuccess, result.Error?.Code);
            Assert.Equal(before.Lines + 1, order.Lines.Count);
        }
        else
        {
            Assert.Equal(Expected.Refusal(actor, WorkOrderAction.EditLines), result.Error);
            Assert.Equal(before, Snapshot.Of(order));
        }
    }

    [Fact]
    public void Editing_a_line_changes_everything_except_its_kind()
    {
        var scenario = Scenario.In(WorkOrderStatus.WaitingForParts);
        var order = scenario.Order;
        scenario.AddLabour();
        var line = order.Lines[0];
        var before = Snapshot.Of(order);

        var result = order.EditLine(line.Id, "Replaced the pump and hose", 2m, 50m, scenario.Technician);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Equal(LineKind.Labour, line.Kind);
        Assert.Equal("Replaced the pump and hose", line.Description);
        Assert.Equal(2m, line.Quantity);
        Assert.Equal(50m, line.UnitPrice);
        Assert.Equal(before.Version + 1, order.Version);
        Assert.Equal(before.HistoryRows, order.History.Count);
    }

    [Fact]
    public void Removing_a_line_raises_the_version()
    {
        var scenario = Scenario.In(WorkOrderStatus.InProgress);
        var order = scenario.Order;
        scenario.AddLabour();
        var before = Snapshot.Of(order);

        var result = order.RemoveLine(order.Lines[0].Id, scenario.Technician);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Empty(order.Lines);
        Assert.Equal(before.Version + 1, order.Version);
    }

    [Fact]
    public void A_manager_can_correct_the_lines_of_a_completed_order()
    {
        var scenario = Scenario.In(WorkOrderStatus.Completed);
        var order = scenario.Order;

        var edit = order.EditLine(order.Lines[0].Id, "Replaced the pump", 2m, 48m, scenario.Manager);
        var add = order.AddLine(LineKind.Part, "Hose", 1m, 12.50m, scenario.Manager);
        var remove = order.RemoveLine(order.Lines[1].Id, scenario.Manager);

        Assert.True(edit.IsSuccess, edit.Error?.Code);
        Assert.True(add.IsSuccess, add.Error?.Code);
        Assert.True(remove.IsSuccess, remove.Error?.Code);
    }

    [Fact]
    public void A_technician_cant_change_the_lines_of_a_completed_order()
    {
        var scenario = Scenario.In(WorkOrderStatus.Completed);
        var order = scenario.Order;
        var before = Snapshot.Of(order);

        var edit = order.EditLine(order.Lines[0].Id, "Replaced the pump", 9m, 48m, scenario.Technician);
        var remove = order.RemoveLine(order.Lines[0].Id, scenario.Technician);

        Assert.Equal("work_order.action_not_allowed", edit.Error?.Code);
        Assert.Equal("work_order.action_not_allowed", remove.Error?.Code);
        Assert.Equal(before, Snapshot.Of(order));
        Assert.Equal(1.5m, order.Lines[0].Quantity);
    }

    [Fact]
    public void The_lines_of_a_closed_order_are_read_only()
    {
        var scenario = Scenario.In(WorkOrderStatus.Closed);
        var order = scenario.Order;
        var before = Snapshot.Of(order);

        var edit = order.EditLine(order.Lines[0].Id, "Replaced the pump", 9m, 48m, scenario.Manager);
        var remove = order.RemoveLine(order.Lines[0].Id, scenario.Manager);

        Assert.Equal("work_order.action_not_allowed", edit.Error?.Code);
        Assert.Equal("work_order.action_not_allowed", remove.Error?.Code);
        Assert.Equal(before, Snapshot.Of(order));
    }

    [Fact]
    public void The_last_labour_line_of_a_completed_order_cant_be_removed()
    {
        var scenario = Scenario.In(WorkOrderStatus.Completed);
        var order = scenario.Order;
        scenario.AddPart();
        var labour = order.Lines.Single(line => line.Kind == LineKind.Labour);
        var before = Snapshot.Of(order);

        var result = order.RemoveLine(labour.Id, scenario.Manager);

        Assert.Equal("work_order.labour_required", result.Error?.Code);
        Assert.Equal(before, Snapshot.Of(order));
    }

    [Fact]
    public void A_labour_line_of_a_completed_order_can_be_removed_while_another_one_stays()
    {
        var scenario = Scenario.In(WorkOrderStatus.Completed);
        var order = scenario.Order;
        scenario.AddLabour();

        var result = order.RemoveLine(order.Lines[0].Id, scenario.Manager);

        Assert.True(result.IsSuccess, result.Error?.Code);
        Assert.Single(order.Lines);
    }

    [Fact]
    public void A_part_line_of_a_completed_order_can_be_removed()
    {
        var scenario = Scenario.In(WorkOrderStatus.Completed);
        var order = scenario.Order;
        scenario.AddPart();
        var part = order.Lines.Single(line => line.Kind == LineKind.Part);

        var result = order.RemoveLine(part.Id, scenario.Manager);

        Assert.True(result.IsSuccess, result.Error?.Code);
    }

    [Fact]
    public void The_last_labour_line_can_be_removed_while_the_order_is_in_progress()
    {
        var scenario = Scenario.In(WorkOrderStatus.InProgress);
        scenario.AddLabour();

        var result = scenario.Order.RemoveLine(scenario.Order.Lines[0].Id, scenario.Technician);

        Assert.True(result.IsSuccess, result.Error?.Code);
    }

    [Fact]
    public void An_unknown_line_is_not_found()
    {
        var scenario = Scenario.In(WorkOrderStatus.InProgress);
        var order = scenario.Order;
        scenario.AddLabour();
        var before = Snapshot.Of(order);

        var edit = order.EditLine(Guid.CreateVersion7(), "Replaced the pump", 1m, 48m, scenario.Manager);
        var remove = order.RemoveLine(Guid.CreateVersion7(), scenario.Manager);

        Assert.Equal("work_order.line_not_found", edit.Error?.Code);
        Assert.Equal("work_order.line_not_found", remove.Error?.Code);
        Assert.Equal(before, Snapshot.Of(order));
    }

    [Theory]
    [MemberData(nameof(AllowedActionsTests.EveryStatusWithLinesAndActor), MemberType = typeof(AllowedActionsTests))]
    public void Editing_a_line_follows_the_specification(WorkOrderStatus status, Actor actor)
    {
        var scenario = Scenario.WithLines(status);
        var order = scenario.Order;
        var line = order.Lines[0];
        var before = Snapshot.Of(order);

        var result = order.EditLine(line.Id, "Replaced the hose", 2m, 50m, scenario.User(actor));

        if (Expected.Allows(status, actor, WorkOrderAction.EditLines))
        {
            Assert.True(result.IsSuccess, result.Error?.Code);
            Assert.Equal("Replaced the hose", line.Description);
        }
        else
        {
            Assert.Equal(Expected.Refusal(actor, WorkOrderAction.EditLines), result.Error);
            Assert.Equal(before, Snapshot.Of(order));
            Assert.Equal("Replaced the pump", line.Description);
            Assert.Equal(1.5m, line.Quantity);
            Assert.Equal(48m, line.UnitPrice);
        }
    }

    [Theory]
    [MemberData(nameof(AllowedActionsTests.EveryStatusWithLinesAndActor), MemberType = typeof(AllowedActionsTests))]
    public void Removing_a_line_follows_the_specification(WorkOrderStatus status, Actor actor)
    {
        var scenario = Scenario.WithLines(status);
        var order = scenario.Order;
        var part = order.Lines[1];
        var before = Snapshot.Of(order);

        var result = order.RemoveLine(part.Id, scenario.User(actor));

        if (Expected.Allows(status, actor, WorkOrderAction.EditLines))
        {
            Assert.True(result.IsSuccess, result.Error?.Code);
            Assert.DoesNotContain(part, order.Lines);
        }
        else
        {
            Assert.Equal(Expected.Refusal(actor, WorkOrderAction.EditLines), result.Error);
            Assert.Equal(before, Snapshot.Of(order));
            Assert.Contains(part, order.Lines);
        }
    }

    /// <summary>The line is looked up before the status is checked, the way 404 comes before 409.</summary>
    [Fact]
    public void An_unknown_line_on_a_closed_order_is_not_found()
    {
        var scenario = Scenario.In(WorkOrderStatus.Closed);
        var order = scenario.Order;

        var edit = order.EditLine(Guid.CreateVersion7(), "Replaced the pump", 1m, 48m, scenario.Manager);
        var remove = order.RemoveLine(Guid.CreateVersion7(), scenario.Manager);

        Assert.Equal("work_order.line_not_found", edit.Error?.Code);
        Assert.Equal("work_order.line_not_found", remove.Error?.Code);
    }

    [Fact]
    public void An_unknown_line_is_not_found_for_another_technician_too()
    {
        var scenario = Scenario.WithLines(WorkOrderStatus.InProgress);
        var order = scenario.Order;

        var edit = order.EditLine(Guid.CreateVersion7(), "Replaced the pump", 1m, 48m, scenario.OtherTechnician);
        var remove = order.RemoveLine(Guid.CreateVersion7(), scenario.OtherTechnician);

        Assert.Equal("work_order.line_not_found", edit.Error?.Code);
        Assert.Equal("work_order.line_not_found", remove.Error?.Code);
    }

    [Fact]
    public void Totals_round_each_line_first_and_then_add_the_lines()
    {
        var scenario = Scenario.In(WorkOrderStatus.InProgress);
        var order = scenario.Order;

        // Each line is 0.025 and rounds to 0.03. Adding first and rounding after would give 0.05.
        order.AddLine(LineKind.Labour, "Short check", 0.5m, 0.05m, scenario.Manager);
        order.AddLine(LineKind.Labour, "Short check", 0.5m, 0.05m, scenario.Manager);
        order.AddLine(LineKind.Part, "Fuse", 3m, 1.20m, scenario.Manager);
        order.AddLine(LineKind.Part, "Screw", 0.5m, 0.01m, scenario.Manager);

        Assert.Equal(0.06m, order.LabourTotal);
        Assert.Equal(3.61m, order.PartsTotal);
        Assert.Equal(3.67m, order.Total);
    }

    [Fact]
    public void An_order_without_lines_has_zero_totals()
    {
        var order = Some.Order(Some.Manager());

        Assert.Equal(0m, order.LabourTotal);
        Assert.Equal(0m, order.PartsTotal);
        Assert.Equal(0m, order.Total);
    }
}
