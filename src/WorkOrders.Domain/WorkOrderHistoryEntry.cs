namespace WorkOrders.Domain;

/// <summary>One row of the history. It has no methods, because history is never edited.</summary>
public sealed class WorkOrderHistoryEntry
{
    internal WorkOrderHistoryEntry(
        HistoryAction action,
        WorkOrderStatus? fromStatus,
        WorkOrderStatus? toStatus,
        Guid? fromTechnicianId,
        Guid? toTechnicianId,
        string? comment,
        Guid changedBy,
        DateTimeOffset changedAt)
    {
        Action = action;
        FromStatus = fromStatus;
        ToStatus = toStatus;
        FromTechnicianId = fromTechnicianId;
        ToTechnicianId = toTechnicianId;
        Comment = comment;
        ChangedBy = changedBy;
        ChangedAt = changedAt;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public HistoryAction Action { get; private set; }

    public WorkOrderStatus? FromStatus { get; private set; }

    public WorkOrderStatus? ToStatus { get; private set; }

    public Guid? FromTechnicianId { get; private set; }

    public Guid? ToTechnicianId { get; private set; }

    public string? Comment { get; private set; }

    public Guid ChangedBy { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }
}
