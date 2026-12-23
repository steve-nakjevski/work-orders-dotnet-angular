namespace WorkOrders.Domain.Tests.StatusRules;

public sealed class AllowedActionsTests
{
    public static TheoryData<WorkOrderStatus, Actor> EveryStatusAndActor()
    {
        var data = new TheoryData<WorkOrderStatus, Actor>();
        foreach (var status in Expected.Statuses)
        {
            foreach (var actor in Expected.Actors)
            {
                data.Add(status, actor);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EveryStatusAndActor))]
    public void Lists_exactly_the_actions_from_the_specification(WorkOrderStatus status, Actor actor)
    {
        var scenario = Scenario.In(status);

        var actions = scenario.Order.AllowedActions(scenario.User(actor));

        Assert.Equal(Expected.Actions(status, actor), actions);
    }

    [Fact]
    public void Complete_is_listed_even_without_a_labour_line()
    {
        var scenario = Scenario.In(WorkOrderStatus.InProgress);

        var actions = scenario.Order.AllowedActions(scenario.Technician);

        Assert.Empty(scenario.Order.Lines);
        Assert.Contains(new AllowedAction(WorkOrderAction.Complete, CommentRequired: false), actions);
    }

    [Fact]
    public void Asking_for_the_list_changes_nothing()
    {
        var scenario = Scenario.In(WorkOrderStatus.Assigned);
        var order = scenario.Order;
        var before = Snapshot.Of(order);

        order.AllowedActions(scenario.Manager);

        Assert.Equal(before, Snapshot.Of(order));
    }

    /// <summary>
    /// The list and the methods use the same rules: an action is listed exactly when
    /// its method is not refused because of the role, the status or the assignment.
    /// </summary>
    [Theory]
    [MemberData(nameof(EveryStatusAndActor))]
    public void An_action_is_listed_exactly_when_its_method_is_not_refused(WorkOrderStatus status, Actor actor)
    {
        WorkOrderAction[] assignee = [WorkOrderAction.Assign, WorkOrderAction.Reassign];
        var calls = new Dictionary<string, (WorkOrderAction[] Actions, Func<Scenario, User, Result> Call)>
        {
            ["Assign"] = (assignee, (s, user) => s.Order.Assign(s.OtherTechnician, user, Scenario.Later)),
            ["Unassign"] = ([WorkOrderAction.Unassign], (s, user) => s.Order.Unassign(user, Scenario.Later)),
            ["AddLine"] = (
                [WorkOrderAction.EditLines],
                (s, user) => s.Order.AddLine(LineKind.Labour, "Checked the seal", 0.5m, 48m, user)),
            ["EditDetails"] = (
                [WorkOrderAction.Edit],
                (s, user) => s.Order.EditDetails("Oven does not heat", null, "Oven", Priority.High, null, user)),
            ["ChangeCustomer"] = (
                [WorkOrderAction.ChangeCustomer],
                (s, user) => s.Order.ChangeCustomer(Some.Customer(), user)),
            ["AddNote"] = (
                [WorkOrderAction.AddNote],
                (s, user) => s.Order.AddNote("Called the customer", user, Scenario.Later)),
        };
        foreach (var action in Expected.StatusActions)
        {
            calls[$"ChangeStatus({action})"] = (
                [action],
                (s, user) => s.Order.ChangeStatus(action, "A comment", user, Scenario.Later));
        }

        foreach (var (name, (actions, call)) in calls)
        {
            var scenario = Scenario.In(status);
            var user = scenario.User(actor);
            var listed = scenario.Order.AllowedActions(user).Any(allowed => actions.Contains(allowed.Action));

            var result = call(scenario, user);

            var refused = result.Error == WorkOrderErrors.RoleNotAllowed
                || result.Error == WorkOrderErrors.ActionNotAllowed
                || result.Error == WorkOrderErrors.CustomerLocked;
            Assert.True(listed == !refused, $"{name}: listed is {listed}, the method answered {result.Error?.Code ?? "ok"}.");
        }
    }
}
