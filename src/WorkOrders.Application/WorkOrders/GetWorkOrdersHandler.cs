using Microsoft.EntityFrameworkCore;
using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

public sealed class GetWorkOrdersHandler(IAppDbContext db, WorkOrderSearch search)
{
    public Task<PagedResponse<WorkOrderListItem>> HandleAsync(
        WorkOrderListQuery query, CancellationToken cancellationToken) =>
        search.Sorted(query).ToPageAsync(query.Page, query.PageSize, ToItems, cancellationToken);

    /// <summary>
    /// The names are joined to the page. As subqueries in the select they would run for every order
    /// before the page too, because the database skips those rows only at the end.
    /// The page has to come first in the joins. Then EF sorts the joined rows again, like the page.
    /// </summary>
    private IQueryable<WorkOrderListItem> ToItems(IQueryable<WorkOrder> page)
    {
        // Each item asks if its order is among the overdue ones, so the rule stays in the domain.
        var overdueOrders = search.Overdue();

        return
            from order in page
            join customer in db.Customers.AsNoTracking() on order.CustomerId equals customer.Id
            join user in db.Users.AsNoTracking() on order.AssignedTechnicianId equals user.Id into technicians
            from technician in technicians.DefaultIfEmpty()
            select new WorkOrderListItem(
                order.Id,
                WorkOrderNumber.Format(order.Number),
                order.Title,
                order.CustomerId,
                customer.Name,
                order.AssignedTechnicianId,
                technician == null ? null : technician.DisplayName,
                order.Priority,
                order.Status,
                order.DueDate,
                overdueOrders.Any(overdue => overdue.Id == order.Id),
                order.CreatedAt,
                order.CompletedAt);
    }
}
