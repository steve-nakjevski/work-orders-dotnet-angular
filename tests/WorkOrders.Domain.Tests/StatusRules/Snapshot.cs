namespace WorkOrders.Domain.Tests.StatusRules;

/// <summary>What a refused action must leave untouched.</summary>
internal sealed record Snapshot(
    WorkOrderStatus Status,
    Guid? AssignedTechnicianId,
    DateTimeOffset? CompletedAt,
    int Version,
    int HistoryRows,
    int Lines)
{
    public static Snapshot Of(WorkOrder order) => new(
        order.Status,
        order.AssignedTechnicianId,
        order.CompletedAt,
        order.Version,
        order.History.Count,
        order.Lines.Count);
}
