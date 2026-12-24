using Microsoft.EntityFrameworkCore;
using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

public sealed class ExportWorkOrdersHandler(
    IAppDbContext db, WorkOrderSearch search, CompanyTime companyTime, IWorkOrderExporter exporter)
{
    public async Task<Result<ExportFile>> HandleAsync(WorkOrderListQuery query, CancellationToken cancellationToken)
    {
        var sorted = search.Sorted(query);

        // Counted first, so a request for too many orders doesn't load them.
        if (await sorted.CountAsync(cancellationToken) > Limits.ExportMaxRows)
        {
            return RequestErrors.ExportTooLarge;
        }

        // The orders come with their lines, so the totals are those of the order itself,
        // rounded the same way as on the details page.
        var orders = await sorted.Include(order => order.Lines).ToListAsync(cancellationToken);

        var customerIds = orders.Select(order => order.CustomerId).Distinct().ToList();
        var customerNames = await db.Customers
            .AsNoTracking()
            .Where(customer => customerIds.Contains(customer.Id))
            .ToDictionaryAsync(customer => customer.Id, customer => customer.Name, cancellationToken);

        var technicianIds = orders.Select(order => order.AssignedTechnicianId).OfType<Guid>().Distinct().ToList();
        var technicianNames = await db.Users
            .AsNoTracking()
            .Where(user => technicianIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.DisplayName, cancellationToken);

        var rows = orders
            .Select(order => new WorkOrderExportRow(
                WorkOrderNumber.Format(order.Number),
                order.Title,
                customerNames[order.CustomerId],
                order.AssignedTechnicianId is { } technicianId ? technicianNames[technicianId] : null,
                order.Priority,
                order.Status,
                order.DueDate,
                companyTime.ClockAt(order.CreatedAt),
                order.CompletedAt is { } completedAt ? companyTime.ClockAt(completedAt) : null,
                order.LabourTotal,
                order.PartsTotal,
                order.Total))
            .ToList();

        return new ExportFile(exporter.Write(rows), $"work-orders-{companyTime.Today:yyyy-MM-dd}.xlsx");
    }
}
