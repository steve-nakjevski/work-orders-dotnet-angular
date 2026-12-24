using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

/// <summary>Writes the rows into a file. The Excel library stays in Infrastructure.</summary>
public interface IWorkOrderExporter
{
    byte[] Write(IReadOnlyList<WorkOrderExportRow> rows);
}

/// <summary>One order in the file. The times are what the clock at the company showed.</summary>
public sealed record WorkOrderExportRow(
    string Number,
    string Title,
    string CustomerName,
    string? TechnicianName,
    Priority Priority,
    WorkOrderStatus Status,
    DateOnly? DueDate,
    DateTime CreatedAt,
    DateTime? CompletedAt,
    decimal LabourTotal,
    decimal PartsTotal,
    decimal Total);

public sealed record ExportFile(byte[] Content, string Name);
