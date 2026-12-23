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
}
