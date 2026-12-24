namespace WorkOrders.Application.Reports;

/// <summary>The answer names its month, because a request without one gets the current month at the company.</summary>
public sealed record MonthlyReportResponse(int Year, int Month, IReadOnlyList<MonthlyReportRow> Rows);

/// <summary>One technician in one month. The average has one decimal and is missing when nothing was completed.</summary>
public sealed record MonthlyReportRow(
    Guid TechnicianId,
    string TechnicianName,
    int Completed,
    decimal? AverageHours,
    int Late,
    decimal LabourTotal,
    decimal PartsTotal);
