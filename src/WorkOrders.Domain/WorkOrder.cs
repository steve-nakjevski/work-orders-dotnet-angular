namespace WorkOrders.Domain;

public sealed class WorkOrder
{
    private readonly List<WorkOrderLine> _lines = [];
    private readonly List<WorkOrderHistoryEntry> _history = [];

    private WorkOrder(
        Guid customerId,
        string title,
        string? description,
        string appliance,
        Priority priority,
        DateOnly? dueDate,
        Guid createdBy,
        DateTimeOffset createdAt)
    {
        CustomerId = customerId;
        Title = title;
        Description = description;
        Appliance = appliance;
        Priority = priority;
        DueDate = dueDate;
        CreatedBy = createdBy;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>Filled by the database sequence when the order is saved.</summary>
    public int Number { get; private set; }

    public Guid CustomerId { get; private set; }

    public string Title { get; private set; }

    public string? Description { get; private set; }

    public string Appliance { get; private set; }

    public Priority Priority { get; private set; }

    public WorkOrderStatus Status { get; private set; } = WorkOrderStatus.New;

    public Guid? AssignedTechnicianId { get; private set; }

    public DateOnly? DueDate { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public int Version { get; private set; } = 1;

    public IReadOnlyList<WorkOrderLine> Lines => _lines;

    public IReadOnlyList<WorkOrderHistoryEntry> History => _history;

    public bool IsOpen => Status is WorkOrderStatus.New
        or WorkOrderStatus.Assigned
        or WorkOrderStatus.InProgress
        or WorkOrderStatus.WaitingForParts;

    public static Result<WorkOrder> Create(
        Customer customer,
        string title,
        string? description,
        string appliance,
        Priority priority,
        DateOnly? dueDate,
        User actor,
        DateTimeOffset now)
    {
        if (actor.Role != Role.Manager)
        {
            return WorkOrderErrors.RoleNotAllowed;
        }

        if (customer.IsArchived)
        {
            return WorkOrderErrors.CustomerArchived;
        }

        var order = new WorkOrder(customer.Id, title, description, appliance, priority, dueDate, actor.Id, now);
        order._history.Add(new WorkOrderHistoryEntry(
            HistoryAction.Create, null, WorkOrderStatus.New, null, null, null, actor.Id, now));
        return order;
    }

    /// <param name="today">Today in the company time zone.</param>
    public bool IsOverdue(DateOnly today) => IsOpen && DueDate < today;

    /// <summary>
    /// The actions this user can ask for now. It asks <see cref="Permit"/> about each one,
    /// so the list and the methods can't disagree.
    /// </summary>
    public IReadOnlyList<AllowedAction> AllowedActions(User actor)
    {
        var allowed = new List<AllowedAction>();
        foreach (var action in Enum.GetValues<WorkOrderAction>())
        {
            var permit = Permit(action, actor);
            if (permit.IsSuccess)
            {
                allowed.Add(new AllowedAction(action, permit.Value.CommentRequired));
            }
        }

        return allowed;
    }

    /// <summary>Assigns a New order, or changes the technician of an order that already has one.</summary>
    public Result Assign(User technician, User actor, DateTimeOffset now) =>
        throw new NotImplementedException();

    public Result Unassign(User actor, DateTimeOffset now) =>
        throw new NotImplementedException();

    /// <summary>Start, wait for parts, resume, complete, reopen, close or cancel.</summary>
    public Result ChangeStatus(WorkOrderAction action, string? comment, User actor, DateTimeOffset now) =>
        throw new NotImplementedException();

    public Result AddLine(LineKind kind, string description, decimal quantity, decimal unitPrice, User actor)
    {
        var permit = Permit(WorkOrderAction.EditLines, actor);
        if (!permit.IsSuccess)
        {
            return permit.Error;
        }

        _lines.Add(new WorkOrderLine(kind, description, quantity, unitPrice));
        BumpVersion();
        return Result.Success();
    }

    /// <summary>
    /// The only place that knows which role may do which action in which status.
    /// It looks at the role first, then at the status and the assignment.
    /// </summary>
    private Result<Transition> Permit(WorkOrderAction action, User actor) =>
        throw new NotImplementedException();

    /// <summary>
    /// Writes the history row for an action that has just been applied.
    /// It compares the values from before with the current ones and fills only the columns that changed.
    /// </summary>
    private void RecordHistory(
        WorkOrderAction action,
        WorkOrderStatus statusBefore,
        Guid? technicianBefore,
        string? comment,
        User actor,
        DateTimeOffset now)
    {
        var statusChanged = statusBefore != Status;
        var technicianChanged = technicianBefore != AssignedTechnicianId;

        _history.Add(new WorkOrderHistoryEntry(
            HistoryActionFor(action),
            statusChanged ? statusBefore : null,
            statusChanged ? Status : null,
            technicianChanged ? technicianBefore : null,
            technicianChanged ? AssignedTechnicianId : null,
            comment,
            actor.Id,
            now));
    }

    private void BumpVersion() => Version++;

    private static HistoryAction HistoryActionFor(WorkOrderAction action) => action switch
    {
        WorkOrderAction.Assign => HistoryAction.Assign,
        WorkOrderAction.Reassign => HistoryAction.Reassign,
        WorkOrderAction.Unassign => HistoryAction.Unassign,
        WorkOrderAction.Start => HistoryAction.Start,
        WorkOrderAction.WaitForParts => HistoryAction.WaitForParts,
        WorkOrderAction.Resume => HistoryAction.Resume,
        WorkOrderAction.Complete => HistoryAction.Complete,
        WorkOrderAction.Reopen => HistoryAction.Reopen,
        WorkOrderAction.Close => HistoryAction.Close,
        WorkOrderAction.Cancel => HistoryAction.Cancel,
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "This action writes no history row."),
    };

    /// <summary>What <see cref="Permit"/> answers when the action is allowed.</summary>
    private sealed record Transition(WorkOrderStatus To, bool CommentRequired);
}
