using Microsoft.EntityFrameworkCore;
using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

public sealed class GetWorkOrdersHandler(IAppDbContext db, WorkOrderSearch search)
{
    public async Task<PagedResponse<WorkOrderListItem>> HandleAsync(
        WorkOrderListQuery query, CancellationToken cancellationToken)
    {
        var customers = db.Customers.AsNoTracking();
        var users = db.Users.AsNoTracking();

        // Each item asks if its order is among the overdue ones, so the rule stays in the domain.
        var overdueOrders = search.Overdue();

        return await search.Sorted(query)
            .Select(order => new WorkOrderListItem(
                order.Id,
                WorkOrderNumber.Format(order.Number),
                order.Title,
                order.CustomerId,
                customers.Where(customer => customer.Id == order.CustomerId).Select(customer => customer.Name).First(),
                order.AssignedTechnicianId,
                users
                    .Where(technician => technician.Id == order.AssignedTechnicianId)
                    .Select(technician => technician.DisplayName)
                    .FirstOrDefault(),
                order.Priority,
                order.Status,
                order.DueDate,
                overdueOrders.Any(overdue => overdue.Id == order.Id),
                order.CreatedAt,
                order.CompletedAt))
            .ToPageAsync(query.Page, query.PageSize, cancellationToken);
    }
}
