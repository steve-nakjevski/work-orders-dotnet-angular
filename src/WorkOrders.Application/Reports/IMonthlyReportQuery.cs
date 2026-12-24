namespace WorkOrders.Application.Reports;

/// <summary>Runs the SQL of the monthly report. The SQL is PostgreSQL, so it stays in Infrastructure.</summary>
public interface IMonthlyReportQuery
{
    /// <param name="from">The first moment of the month.</param>
    /// <param name="to">The first moment of the next month.</param>
    /// <param name="timeZone">The company time zone, to tell on which day an order was completed.</param>
    Task<List<MonthlyReportRow>> RunAsync(
        DateTimeOffset from, DateTimeOffset to, string timeZone, CancellationToken cancellationToken);
}
