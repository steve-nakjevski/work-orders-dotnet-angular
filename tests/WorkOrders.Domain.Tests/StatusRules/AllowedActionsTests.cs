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

    public static TheoryData<WorkOrderStatus, Actor> EveryStatusWithLinesAndActor()
    {
        var data = new TheoryData<WorkOrderStatus, Actor>();
        foreach (var status in Expected.StatusesWithLines)
        {
            foreach (var actor in Expected.Actors)
            {
                data.Add(status, actor);
            }
        }

        return data;
    }

    public static TheoryData<WorkOrderStatus, Actor, StatusAction> EveryStatusActorAndStatusAction()
    {
        var data = new TheoryData<WorkOrderStatus, Actor, StatusAction>();
        foreach (var status in Expected.Statuses)
        {
            foreach (var actor in Expected.Actors)
            {
                foreach (var action in Expected.StatusActions)
                {
                    data.Add(status, actor, action);
                }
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

    // The tests below show that the list and the methods use the same rules: an action is listed
    // exactly when its method is not refused because of the role, the status or the assignment.

    [Theory]
    [MemberData(nameof(EveryStatusAndActor))]
    public void Assign_is_listed_exactly_when_it_is_not_refused(WorkOrderStatus status, Actor actor)
    {
        var scenario = Scenario.In(status);
        var user = scenario.User(actor);
        var listed = IsListed(scenario, user, WorkOrderAction.Assign, WorkOrderAction.Reassign);

        var result = scenario.Order.Assign(scenario.OtherTechnician, user, Scenario.Later);

        AssertListedExactlyWhenNotRefused(listed, result);
    }

    [Theory]
    [MemberData(nameof(EveryStatusAndActor))]
    public void Unassign_is_listed_exactly_when_it_is_not_refused(WorkOrderStatus status, Actor actor)
    {
        var scenario = Scenario.In(status);
        var user = scenario.User(actor);
        var listed = IsListed(scenario, user, WorkOrderAction.Unassign);

        var result = scenario.Order.Unassign(user, Scenario.Later);

        AssertListedExactlyWhenNotRefused(listed, result);
    }

    [Theory]
    [MemberData(nameof(EveryStatusActorAndStatusAction))]
    public void A_status_action_is_listed_exactly_when_it_is_not_refused(
        WorkOrderStatus status, Actor actor, StatusAction action)
    {
        var scenario = Scenario.In(status);
        var user = scenario.User(actor);
        var listed = IsListed(scenario, user, Expected.ActionOf(action));

        var result = scenario.Order.ChangeStatus(action, "A comment", user, Scenario.Later);

        AssertListedExactlyWhenNotRefused(listed, result);
    }

    [Theory]
    [MemberData(nameof(EveryStatusAndActor))]
    public void Edit_is_listed_exactly_when_it_is_not_refused(WorkOrderStatus status, Actor actor)
    {
        var scenario = Scenario.In(status);
        var user = scenario.User(actor);
        var listed = IsListed(scenario, user, WorkOrderAction.Edit);

        var result = scenario.Order.EditDetails("Oven does not heat", null, "Oven", Priority.High, null, user);

        AssertListedExactlyWhenNotRefused(listed, result);
    }

    [Theory]
    [MemberData(nameof(EveryStatusAndActor))]
    public void ChangeCustomer_is_listed_exactly_when_it_is_not_refused(WorkOrderStatus status, Actor actor)
    {
        var scenario = Scenario.In(status);
        var user = scenario.User(actor);
        var listed = IsListed(scenario, user, WorkOrderAction.ChangeCustomer);

        var result = scenario.Order.ChangeCustomer(Some.Customer(), user);

        AssertListedExactlyWhenNotRefused(listed, result);
    }

    [Theory]
    [MemberData(nameof(EveryStatusAndActor))]
    public void AddNote_is_listed_exactly_when_it_is_not_refused(WorkOrderStatus status, Actor actor)
    {
        var scenario = Scenario.In(status);
        var user = scenario.User(actor);
        var listed = IsListed(scenario, user, WorkOrderAction.AddNote);

        var result = scenario.Order.AddNote("Called the customer", user, Scenario.Later);

        AssertListedExactlyWhenNotRefused(listed, result);
    }

    [Theory]
    [MemberData(nameof(EveryStatusAndActor))]
    public void EditLines_is_listed_exactly_when_adding_a_line_is_not_refused(WorkOrderStatus status, Actor actor)
    {
        var scenario = Scenario.In(status);
        var user = scenario.User(actor);
        var listed = IsListed(scenario, user, WorkOrderAction.EditLines);

        var result = scenario.Order.AddLine(LineKind.Labour, "Checked the seal", 0.5m, 48m, user);

        AssertListedExactlyWhenNotRefused(listed, result);
    }

    [Theory]
    [MemberData(nameof(EveryStatusWithLinesAndActor))]
    public void EditLines_is_listed_exactly_when_editing_a_line_is_not_refused(WorkOrderStatus status, Actor actor)
    {
        var scenario = Scenario.WithLines(status);
        var user = scenario.User(actor);
        var listed = IsListed(scenario, user, WorkOrderAction.EditLines);

        var result = scenario.Order.EditLine(scenario.Order.Lines[0].Id, "Replaced the hose", 2m, 48m, user);

        AssertListedExactlyWhenNotRefused(listed, result);
    }

    [Theory]
    [MemberData(nameof(EveryStatusWithLinesAndActor))]
    public void EditLines_is_listed_exactly_when_removing_a_line_is_not_refused(WorkOrderStatus status, Actor actor)
    {
        var scenario = Scenario.WithLines(status);
        var user = scenario.User(actor);
        var listed = IsListed(scenario, user, WorkOrderAction.EditLines);

        var result = scenario.Order.RemoveLine(scenario.Order.Lines[1].Id, user);

        AssertListedExactlyWhenNotRefused(listed, result);
    }

    private static bool IsListed(Scenario scenario, User user, params WorkOrderAction[] actions) =>
        scenario.Order.AllowedActions(user).Any(allowed => actions.Contains(allowed.Action));

    private static void AssertListedExactlyWhenNotRefused(bool listed, Result result)
    {
        var refused = result.Error == WorkOrderErrors.RoleNotAllowed
            || result.Error == WorkOrderErrors.ActionNotAllowed
            || result.Error == WorkOrderErrors.CustomerLocked;

        Assert.True(listed == !refused, $"Listed is {listed}, the method answered {result.Error?.Code ?? "ok"}.");
    }
}
