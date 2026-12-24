using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

public sealed record WorkOrderListItem(
    Guid Id,
    string Number,
    string Title,
    Guid CustomerId,
    string CustomerName,
    Guid? TechnicianId,
    string? TechnicianName,
    Priority Priority,
    WorkOrderStatus Status,
    DateOnly? DueDate,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);
