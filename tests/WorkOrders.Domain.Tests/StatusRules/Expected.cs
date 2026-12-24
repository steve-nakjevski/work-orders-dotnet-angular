using static WorkOrders.Domain.WorkOrderAction;
using static WorkOrders.Domain.WorkOrderStatus;

namespace WorkOrders.Domain.Tests.StatusRules;

/// <summary>
/// Sections 2 and 3 of the specification written out as a table: who may do what in which status.
/// The tests compare the order with this table.
/// </summary>
internal static class Expected
{
    public static readonly WorkOrderStatus[] Statuses = Enum.GetValues<WorkOrderStatus>();

    public static readonly Actor[] Actors = Enum.GetValues<Actor>();

    public static readonly StatusAction[] StatusActions = Enum.GetValues<StatusAction>();

    /// <summary>Lines can be added only from In progress on, so New and Assigned never have any.</summary>
    public static readonly WorkOrderStatus[] StatusesWithLines =
        [InProgress, WaitingForParts, Completed, Closed, Cancelled];

    /// <summary>The actions a technician can never do, in any status.</summary>
    public static readonly WorkOrderAction[] ManagerOnly =
        [Edit, ChangeCustomer, Assign, Reassign, Unassign, Reopen, Close, Cancel];

    /// <summary>In the order of the <see cref="WorkOrderAction"/> enum.</summary>
    public static AllowedAction[] Actions(WorkOrderStatus status, Actor actor) => (status, actor) switch
    {
        (New, Actor.Manager) =>
            [Plain(Edit), Plain(ChangeCustomer), Plain(Assign), WithComment(Cancel), Plain(AddNote)],
        (Assigned, Actor.Manager) =>
            [Plain(Edit), Plain(Reassign), Plain(Unassign), Plain(Start), WithComment(Cancel), Plain(AddNote)],
        (InProgress, Actor.Manager) =>
        [
            Plain(Edit), Plain(Reassign), WithComment(WaitForParts), Plain(Complete), WithComment(Cancel),
            Plain(AddNote), Plain(EditLines),
        ],
        (WaitingForParts, Actor.Manager) =>
            [Plain(Edit), Plain(Reassign), Plain(Resume), WithComment(Cancel), Plain(AddNote), Plain(EditLines)],
        (Completed, Actor.Manager) =>
            [Plain(Edit), WithComment(Reopen), Plain(Close), Plain(AddNote), Plain(EditLines)],

        (Assigned, Actor.AssignedTechnician) => [Plain(Start), Plain(AddNote)],
        (InProgress, Actor.AssignedTechnician) =>
            [WithComment(WaitForParts), Plain(Complete), Plain(AddNote), Plain(EditLines)],
        (WaitingForParts, Actor.AssignedTechnician) => [Plain(Resume), Plain(AddNote), Plain(EditLines)],
        (Completed, Actor.AssignedTechnician) => [Plain(AddNote)],

        // Closed and Cancelled are final. A New order has no technician. Another technician gets nothing.
        _ => [],
    };

    public static bool Allows(WorkOrderStatus status, Actor actor, WorkOrderAction action) =>
        Actions(status, actor).Any(allowed => allowed.Action == action);

    /// <summary>The error for an action that the table does not allow.</summary>
    public static Error Refusal(Actor actor, WorkOrderAction action) =>
        actor != Actor.Manager && ManagerOnly.Contains(action)
            ? WorkOrderErrors.RoleNotAllowed
            : WorkOrderErrors.ActionNotAllowed;

    public static WorkOrderAction ActionOf(StatusAction action) => action switch
    {
        StatusAction.Start => Start,
        StatusAction.WaitForParts => WaitForParts,
        StatusAction.Resume => Resume,
        StatusAction.Complete => Complete,
        StatusAction.Reopen => Reopen,
        StatusAction.Close => Close,
        _ => Cancel,
    };

    private static AllowedAction Plain(WorkOrderAction action) => new(action, CommentRequired: false);

    private static AllowedAction WithComment(WorkOrderAction action) => new(action, CommentRequired: true);
}
