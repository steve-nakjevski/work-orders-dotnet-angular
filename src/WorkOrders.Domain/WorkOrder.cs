using System.Linq.Expressions;
using static WorkOrders.Domain.WorkOrderStatus;

namespace WorkOrders.Domain;

public sealed class WorkOrder
{
    private readonly List<WorkOrderLine> _lines = [];
    private readonly List<WorkOrderNote> _notes = [];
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

    public WorkOrderStatus Status { get; private set; } = New;

    public Guid? AssignedTechnicianId { get; private set; }

    public DateOnly? DueDate { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public int Version { get; private set; } = 1;

    public IReadOnlyList<WorkOrderLine> Lines => _lines;

    public IReadOnlyList<WorkOrderNote> Notes => _notes;

    public IReadOnlyList<WorkOrderHistoryEntry> History => _history;

    public decimal LabourTotal => TotalOf(LineKind.Labour);

    public decimal PartsTotal => TotalOf(LineKind.Part);

    public decimal Total => LabourTotal + PartsTotal;

    public bool IsOpen => Status is New or Assigned or InProgress or WaitingForParts;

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
            HistoryAction.Create, null, New, null, null, null, actor.Id, now));
        return order;
    }

    /// <param name="today">Today in the company time zone.</param>
    public bool IsOverdue(DateOnly today) => IsOpen && DueDate < today;

    /// <summary>
    /// The same rule as <see cref="IsOverdue"/>, in a form the database can run, for the list filter.
    /// It can't call IsOpen, so it names the open statuses again. A test checks that the two agree.
    /// </summary>
    /// <param name="today">Today in the company time zone.</param>
    public static Expression<Func<WorkOrder, bool>> OverdueOn(DateOnly today) =>
        order => (order.Status == New
                || order.Status == Assigned
                || order.Status == InProgress
                || order.Status == WaitingForParts)
            && order.DueDate < today;

    /// <summary>Due today or tomorrow, and still open. The list marks these orders before they are overdue.</summary>
    /// <param name="today">Today in the company time zone.</param>
    public bool IsDueSoon(DateOnly today) => IsOpen && DueDate >= today && DueDate <= today.AddDays(1);

    /// <summary>
    /// The same rule as <see cref="IsDueSoon"/>, in a form the database can run, for the rows of the list.
    /// A test checks that the two agree.
    /// </summary>
    /// <param name="today">Today in the company time zone.</param>
    public static Expression<Func<WorkOrder, bool>> DueSoonOn(DateOnly today)
    {
        var tomorrow = today.AddDays(1);

        return order => (order.Status == New
                || order.Status == Assigned
                || order.Status == InProgress
                || order.Status == WaitingForParts)
            && order.DueDate >= today
            && order.DueDate <= tomorrow;
    }

    /// <summary>An order completed on its due date was on time. The monthly report counts late orders the same way.</summary>
    /// <param name="completedOn">The day of completion in the company time zone.</param>
    public static bool WasOnTime(DateOnly dueDate, DateOnly completedOn) => completedOn <= dueDate;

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
    public Result Assign(User technician, User actor, DateTimeOffset now)
    {
        var action = AssignedTechnicianId is null ? WorkOrderAction.Assign : WorkOrderAction.Reassign;
        var permit = Permit(action, actor);
        if (!permit.IsSuccess)
        {
            return permit.Error;
        }

        if (technician.Id == AssignedTechnicianId)
        {
            return Result.Success();
        }

        if (technician.Role != Role.Technician || !technician.IsActive)
        {
            return WorkOrderErrors.TechnicianNotAvailable;
        }

        var statusBefore = Status;
        var technicianBefore = AssignedTechnicianId;
        Status = permit.Value.To;
        AssignedTechnicianId = technician.Id;
        RecordHistory(action, statusBefore, technicianBefore, null, actor, now);
        BumpVersion();
        return Result.Success();
    }

    public Result Unassign(User actor, DateTimeOffset now)
    {
        var permit = Permit(WorkOrderAction.Unassign, actor);
        if (!permit.IsSuccess)
        {
            return permit.Error;
        }

        var statusBefore = Status;
        var technicianBefore = AssignedTechnicianId;
        Status = permit.Value.To;
        AssignedTechnicianId = null;
        RecordHistory(WorkOrderAction.Unassign, statusBefore, technicianBefore, null, actor, now);
        BumpVersion();
        return Result.Success();
    }

    public Result ChangeStatus(StatusAction statusAction, string? comment, User actor, DateTimeOffset now)
    {
        var action = ActionFor(statusAction);
        var permit = Permit(action, actor);
        if (!permit.IsSuccess)
        {
            return permit.Error;
        }

        if (permit.Value.CommentRequired && string.IsNullOrWhiteSpace(comment))
        {
            return WorkOrderErrors.CommentRequired;
        }

        if (action == WorkOrderAction.Complete && !_lines.Any(line => line.Kind == LineKind.Labour))
        {
            return WorkOrderErrors.LabourRequired;
        }

        var statusBefore = Status;
        Status = permit.Value.To;
        if (action == WorkOrderAction.Complete)
        {
            CompletedAt = now;
        }
        else if (action == WorkOrderAction.Reopen)
        {
            CompletedAt = null;
        }

        RecordHistory(action, statusBefore, AssignedTechnicianId, comment, actor, now);
        BumpVersion();
        return Result.Success();
    }

    public Result EditDetails(
        string title,
        string? description,
        string appliance,
        Priority priority,
        DateOnly? dueDate,
        User actor)
    {
        var permit = Permit(WorkOrderAction.Edit, actor);
        if (!permit.IsSuccess)
        {
            return permit.Error;
        }

        var unchanged = title == Title
            && description == Description
            && appliance == Appliance
            && priority == Priority
            && dueDate == DueDate;
        if (unchanged)
        {
            return Result.Success();
        }

        Title = title;
        Description = description;
        Appliance = appliance;
        Priority = priority;
        DueDate = dueDate;
        BumpVersion();
        return Result.Success();
    }

    /// <summary>
    /// Sending the customer the order already has is fine in any status,
    /// because the edit form always sends the customer along.
    /// One request can change the customer and the details. Call this method first:
    /// when it refuses, nothing has been changed yet.
    /// </summary>
    public Result ChangeCustomer(Customer customer, User actor)
    {
        var permit = Permit(WorkOrderAction.ChangeCustomer, actor);
        if (permit.Error == WorkOrderErrors.RoleNotAllowed)
        {
            return permit.Error;
        }

        if (customer.Id == CustomerId)
        {
            return Result.Success();
        }

        if (!permit.IsSuccess)
        {
            return WorkOrderErrors.CustomerLocked;
        }

        if (customer.IsArchived)
        {
            return WorkOrderErrors.CustomerArchived;
        }

        CustomerId = customer.Id;
        BumpVersion();
        return Result.Success();
    }

    /// <summary>A note doesn't raise the version, so it never collides with someone else's edit.</summary>
    public Result AddNote(string text, User actor, DateTimeOffset now)
    {
        var permit = Permit(WorkOrderAction.AddNote, actor);
        if (!permit.IsSuccess)
        {
            return permit.Error;
        }

        _notes.Add(new WorkOrderNote(actor.Id, text, now));
        return Result.Success();
    }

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

    public Result EditLine(Guid lineId, string description, decimal quantity, decimal unitPrice, User actor)
    {
        var line = _lines.Find(candidate => candidate.Id == lineId);
        if (line is null)
        {
            return WorkOrderErrors.LineNotFound;
        }

        var permit = Permit(WorkOrderAction.EditLines, actor);
        if (!permit.IsSuccess)
        {
            return permit.Error;
        }

        line.Update(description, quantity, unitPrice);
        BumpVersion();
        return Result.Success();
    }

    public Result RemoveLine(Guid lineId, User actor)
    {
        var line = _lines.Find(candidate => candidate.Id == lineId);
        if (line is null)
        {
            return WorkOrderErrors.LineNotFound;
        }

        var permit = Permit(WorkOrderAction.EditLines, actor);
        if (!permit.IsSuccess)
        {
            return permit.Error;
        }

        var isLastLabourLine = line.Kind == LineKind.Labour
            && _lines.Count(candidate => candidate.Kind == LineKind.Labour) == 1;
        if (Status is Completed && isLastLabourLine)
        {
            return WorkOrderErrors.LabourRequired;
        }

        _lines.Remove(line);
        BumpVersion();
        return Result.Success();
    }

    /// <summary>
    /// Decides which role may do which action in which status, for every action on an existing order.
    /// It looks at the role first, then at the status and the assignment.
    /// <see cref="Create"/> checks the role itself, because there is no order yet.
    /// </summary>
    private Result<Transition> Permit(WorkOrderAction action, User actor)
    {
        var isManager = actor.Role == Role.Manager;
        if (!isManager && IsManagerOnly(action))
        {
            return WorkOrderErrors.RoleNotAllowed;
        }

        if (!isManager && actor.Id != AssignedTechnicianId)
        {
            return WorkOrderErrors.ActionNotAllowed;
        }

        var isFinal = Status is Closed or Cancelled;
        Transition? transition = action switch
        {
            WorkOrderAction.Edit when !isFinal => new(Status, false),
            WorkOrderAction.AddNote when !isFinal => new(Status, false),
            WorkOrderAction.ChangeCustomer when Status is New => new(Status, false),
            WorkOrderAction.EditLines when Status is InProgress or WaitingForParts => new(Status, false),
            WorkOrderAction.EditLines when Status is Completed && isManager => new(Status, false),

            WorkOrderAction.Assign when Status is New => new(Assigned, false),
            WorkOrderAction.Reassign when Status is Assigned or InProgress or WaitingForParts => new(Status, false),
            WorkOrderAction.Unassign when Status is Assigned => new(New, false),

            WorkOrderAction.Start when Status is Assigned => new(InProgress, false),
            WorkOrderAction.WaitForParts when Status is InProgress => new(WaitingForParts, CommentRequired: true),
            WorkOrderAction.Resume when Status is WaitingForParts => new(InProgress, false),
            WorkOrderAction.Complete when Status is InProgress => new(Completed, false),
            WorkOrderAction.Reopen when Status is Completed => new(InProgress, CommentRequired: true),
            WorkOrderAction.Close when Status is Completed => new(Closed, false),
            WorkOrderAction.Cancel when IsOpen => new(Cancelled, CommentRequired: true),

            _ => null,
        };

        if (transition is null)
        {
            return WorkOrderErrors.ActionNotAllowed;
        }

        return transition;
    }

    /// <summary>Actions a technician can never do, in any status.</summary>
    private static bool IsManagerOnly(WorkOrderAction action) => action
        is WorkOrderAction.Edit
        or WorkOrderAction.ChangeCustomer
        or WorkOrderAction.Assign
        or WorkOrderAction.Reassign
        or WorkOrderAction.Unassign
        or WorkOrderAction.Reopen
        or WorkOrderAction.Close
        or WorkOrderAction.Cancel;

    private static WorkOrderAction ActionFor(StatusAction action) => action switch
    {
        StatusAction.Start => WorkOrderAction.Start,
        StatusAction.WaitForParts => WorkOrderAction.WaitForParts,
        StatusAction.Resume => WorkOrderAction.Resume,
        StatusAction.Complete => WorkOrderAction.Complete,
        StatusAction.Reopen => WorkOrderAction.Reopen,
        StatusAction.Close => WorkOrderAction.Close,
        StatusAction.Cancel => WorkOrderAction.Cancel,
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown status action."),
    };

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

    private decimal TotalOf(LineKind kind) => _lines.Where(line => line.Kind == kind).Sum(line => line.Total);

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
