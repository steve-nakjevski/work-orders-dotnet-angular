using System.Text.Json;
using System.Text.Json.Serialization;
using static WorkOrders.Domain.WorkOrderAction;
using static WorkOrders.Domain.WorkOrderStatus;

namespace WorkOrders.Domain.Tests.StatusRules;

/// <summary>
/// Sections 2 and 3 of the specification written out as a table: who may do what in which status.
/// The tests compare the order with this table. It is the file tests/allowed-actions.json, because the
/// browser demo has a copy of the rules and its tests compare that copy with the same file.
/// </summary>
internal static class Expected
{
    private static readonly Table TheTable = ReadTable();

    public static readonly WorkOrderStatus[] Statuses = Enum.GetValues<WorkOrderStatus>();

    public static readonly Actor[] Actors = Enum.GetValues<Actor>();

    public static readonly StatusAction[] StatusActions = Enum.GetValues<StatusAction>();

    /// <summary>Lines can be added only from In progress on, so New and Assigned never have any.</summary>
    public static readonly WorkOrderStatus[] StatusesWithLines =
        [InProgress, WaitingForParts, Completed, Closed, Cancelled];

    /// <summary>The actions a technician can never do, in any status.</summary>
    public static readonly WorkOrderAction[] ManagerOnly =
        [Edit, ChangeCustomer, Assign, Reassign, Unassign, Reopen, Close, Cancel];

    /// <summary>In the order of the <see cref="WorkOrderAction"/> enum. Another technician gets nothing.</summary>
    public static AllowedAction[] Actions(WorkOrderStatus status, Actor actor)
    {
        var actions = actor switch
        {
            Actor.Manager => TheTable.Allowed[status].Manager,
            Actor.AssignedTechnician => TheTable.Allowed[status].AssignedTechnician,
            _ => [],
        };

        return [.. actions.Select(action => new AllowedAction(action, TheTable.CommentRequired.Contains(action)))];
    }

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

    private static Table ReadTable()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            RespectRequiredConstructorParameters = true,
        };
        var json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "allowed-actions.json"));
        return JsonSerializer.Deserialize<Table>(json, options)!;
    }

    private sealed record Table(
        WorkOrderAction[] CommentRequired, Dictionary<WorkOrderStatus, ActionsByActor> Allowed);

    private sealed record ActionsByActor(WorkOrderAction[] Manager, WorkOrderAction[] AssignedTechnician);
}
