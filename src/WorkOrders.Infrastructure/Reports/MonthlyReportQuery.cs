using Microsoft.EntityFrameworkCore;
using WorkOrders.Application.Reports;
using WorkOrders.Infrastructure.Persistence;

namespace WorkOrders.Infrastructure.Reports;

internal sealed class MonthlyReportQuery(AppDbContext db) : IMonthlyReportQuery
{
    /// <summary>
    /// The values in braces are sent as parameters, not as text in the SQL.
    ///
    /// "done" has the orders of the month. "totals" adds up the lines of each of them, so it has one row
    /// per order. Joining the lines directly would repeat an order once per line, and the count and
    /// the average would be wrong.
    ///
    /// ROUND on numeric rounds a half away from zero, like the totals on the details page.
    /// </summary>
    public Task<List<MonthlyReportRow>> RunAsync(
        DateTimeOffset from, DateTimeOffset to, string timeZone, CancellationToken cancellationToken) =>
        db.Database
            .SqlQuery<MonthlyReportRow>(
                $"""
                WITH done AS (
                    SELECT id, assigned_technician_id, created_at, completed_at, due_date
                    FROM work_orders
                    WHERE status IN ('Completed', 'Closed')
                      AND completed_at >= {from}
                      AND completed_at < {to}
                ),
                totals AS (
                    SELECT line.work_order_id,
                           SUM(ROUND(line.quantity * line.unit_price, 2)) FILTER (WHERE line.kind = 'Labour') AS labour,
                           SUM(ROUND(line.quantity * line.unit_price, 2)) FILTER (WHERE line.kind = 'Part') AS parts
                    FROM work_order_lines AS line
                    JOIN done ON done.id = line.work_order_id
                    GROUP BY line.work_order_id
                )
                SELECT u.id AS "TechnicianId",
                       u.display_name AS "TechnicianName",
                       COUNT(done.id)::int AS "Completed",
                       ROUND(AVG(EXTRACT(EPOCH FROM done.completed_at - done.created_at)) / 3600, 1) AS "AverageHours",
                       (COUNT(*) FILTER (
                           WHERE (done.completed_at AT TIME ZONE {timeZone})::date > done.due_date))::int AS "Late",
                       COALESCE(SUM(totals.labour), 0) AS "LabourTotal",
                       COALESCE(SUM(totals.parts), 0) AS "PartsTotal"
                FROM users AS u
                LEFT JOIN done ON done.assigned_technician_id = u.id
                LEFT JOIN totals ON totals.work_order_id = done.id
                WHERE (u.role = 'Technician' AND u.is_active) OR done.id IS NOT NULL
                GROUP BY u.id, u.display_name
                ORDER BY u.display_name, u.id
                """)
            .ToListAsync(cancellationToken);
}
