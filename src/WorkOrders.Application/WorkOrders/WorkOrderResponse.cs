using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

/// <summary>Everything the details page shows. Every change of an order answers with this too.</summary>
public sealed record WorkOrderResponse(
    Guid Id,
    string Number,
    string Title,
    string? Description,
    string Appliance,
    Priority Priority,
    WorkOrderStatus Status,
    DateOnly? DueDate,
    bool IsOverdue,
    DateTimeOffset CreatedAt,
    string CreatedByName,
    DateTimeOffset? CompletedAt,
    int Version,
    WorkOrderCustomer Customer,
    WorkOrderTechnician? Technician,
    IReadOnlyList<WorkOrderLineResponse> Lines,
    decimal LabourTotal,
    decimal PartsTotal,
    decimal Total,
    IReadOnlyList<WorkOrderNoteResponse> Notes,
    IReadOnlyList<WorkOrderHistoryResponse> History,
    IReadOnlyList<AllowedAction> AllowedActions);

/// <summary>The email is empty for a technician.</summary>
public sealed record WorkOrderCustomer(Guid Id, string Name, string Phone, string? Email, string? Address, bool IsArchived);

public sealed record WorkOrderTechnician(Guid Id, string DisplayName);

public sealed record WorkOrderLineResponse(
    Guid Id, LineKind Kind, string Description, decimal Quantity, decimal UnitPrice, decimal Total);

public sealed record WorkOrderNoteResponse(Guid Id, string Text, string AuthorName, DateTimeOffset CreatedAt);

public sealed record WorkOrderHistoryResponse(
    Guid Id,
    HistoryAction Action,
    WorkOrderStatus? FromStatus,
    WorkOrderStatus? ToStatus,
    string? FromTechnicianName,
    string? ToTechnicianName,
    string? Comment,
    string ChangedByName,
    DateTimeOffset ChangedAt);
