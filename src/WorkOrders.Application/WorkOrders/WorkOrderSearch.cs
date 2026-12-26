using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Application.Validation;
using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

/// <summary>
/// The filters and the sort of the work order list. The list, the Excel export and the dashboard
/// all ask here, so a number on the dashboard and a row in the file can't differ from the list.
/// </summary>
public sealed class WorkOrderSearch(IAppDbContext db, ICurrentUser user, CompanyTime companyTime)
{
    /// <summary>The orders the user may see that match the filters, in no fixed order.</summary>
    public IQueryable<WorkOrder> Filtered(WorkOrderListQuery query)
    {
        var customers = db.Customers.AsNoTracking();
        var orders = db.WorkOrders.AsNoTracking().VisibleTo(user);

        // The overdue rule is in the domain, so it is not written again here.
        var overdueOrders = Overdue();

        var statuses = (query.Status ?? [])
            .Select(Rules.ParseChoice<WorkOrderStatus>)
            .OfType<WorkOrderStatus>()
            .ToArray();
        if (statuses.Length > 0)
        {
            orders = orders.Where(order => statuses.Contains(order.Status));
        }

        if (Rules.ParseChoice<Priority>(query.Priority) is { } priority)
        {
            orders = orders.Where(order => order.Priority == priority);
        }

        // For a technician this works on top of their own orders. Another technician's id gives an empty list.
        if (query.TechnicianId is { } technicianId)
        {
            orders = orders.Where(order => order.AssignedTechnicianId == technicianId);
        }

        if (query.CustomerId is { } customerId)
        {
            orders = orders.Where(order => order.CustomerId == customerId);
        }

        if (query.Overdue == true)
        {
            orders = orders.Where(order => overdueOrders.Any(overdue => overdue.Id == order.Id));
        }

        // A day ends where the next one starts. That is not always 24 hours later.
        if (query.CreatedFrom is { } createdFrom)
        {
            var start = companyTime.StartOf(createdFrom);
            orders = orders.Where(order => order.CreatedAt >= start);
        }

        if (query.CreatedTo is { } createdTo)
        {
            var end = companyTime.StartOf(createdTo.AddDays(1));
            orders = orders.Where(order => order.CreatedAt < end);
        }

        if (query.CompletedFrom is { } completedFrom)
        {
            var start = companyTime.StartOf(completedFrom);
            orders = orders.Where(order => order.CompletedAt >= start);
        }

        if (query.CompletedTo is { } completedTo)
        {
            var end = companyTime.StartOf(completedTo.AddDays(1));
            orders = orders.Where(order => order.CompletedAt < end);
        }

        // A due date is a day without a time, so it is compared as it is. An order without one never matches.
        if (query.DueFrom is { } dueFrom)
        {
            orders = orders.Where(order => order.DueDate >= dueFrom);
        }

        if (query.DueTo is { } dueTo)
        {
            orders = orders.Where(order => order.DueDate <= dueTo);
        }

        if (Rules.TrimToNull(query.Search) is { } search)
        {
            // Lower case on both sides, because the search doesn't care about case.
            // The number is searched as it is shown, so "WO-000123" and "123" both find it.
            var text = search.ToLowerInvariant();
            var prefix = WorkOrderNumber.Prefix.ToLowerInvariant();
            orders = orders.Where(order =>
                order.Title.ToLower().Contains(text)
                || (prefix + order.Number.ToString().PadLeft(WorkOrderNumber.Digits, '0')).Contains(text)
                || customers.Any(customer =>
                    customer.Id == order.CustomerId && customer.Name.ToLower().Contains(text)));
        }

        return orders;
    }

    /// <summary>The same orders in the order the query asks for. Without a sort, the newest number comes first.</summary>
    public IQueryable<WorkOrder> Sorted(WorkOrderListQuery query)
    {
        var sort = Rules.ParseChoice<WorkOrderSort>(query.Sort) ?? WorkOrderSort.Number;
        var direction = Rules.ParseChoice<SortDirection>(query.Direction) ?? SortDirection.Desc;

        return Sort(Filtered(query), sort, direction);
    }

    /// <summary>The orders that are overdue today at the company.</summary>
    public IQueryable<WorkOrder> Overdue() =>
        db.WorkOrders.AsNoTracking().Where(WorkOrder.OverdueOn(companyTime.Today));

    /// <summary>
    /// The rows of the list for these orders, in their order.
    /// The names are joined to the page. As subqueries in the select they would run for every order
    /// before the page too, because the database skips those rows only at the end.
    /// The page has to come first in the joins. Then EF sorts the joined rows again, like the page.
    /// </summary>
    public IQueryable<WorkOrderListItem> ToItems(IQueryable<WorkOrder> page)
    {
        // Each item asks if its order is among the overdue ones, so the rule stays in the domain.
        // The same goes for the orders that are due soon.
        var overdueOrders = Overdue();
        var dueSoonOrders = db.WorkOrders.AsNoTracking().Where(WorkOrder.DueSoonOn(companyTime.Today));

        return
            from order in page
            join customer in db.Customers.AsNoTracking() on order.CustomerId equals customer.Id
            join assigned in db.Users.AsNoTracking() on order.AssignedTechnicianId equals assigned.Id into technicians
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
                dueSoonOrders.Any(dueSoon => dueSoon.Id == order.Id),
                order.CreatedAt,
                order.CompletedAt);
    }

    /// <summary>
    /// Every sort ends with the order number, which is unique. Without it, orders with the same value
    /// have no fixed order, and one can show on two pages or on none.
    /// </summary>
    private static IQueryable<WorkOrder> Sort(IQueryable<WorkOrder> orders, WorkOrderSort sort, SortDirection direction)
    {
        var descending = direction == SortDirection.Desc;

        IOrderedQueryable<WorkOrder> sorted = sort switch
        {
            // The priority is stored as text. Sorted as text it would be High, Low, Normal, Urgent.
            WorkOrderSort.Priority => By(
                orders.OrderBy(order => 0),
                order => order.Priority == Priority.Low ? 0
                    : order.Priority == Priority.Normal ? 1
                    : order.Priority == Priority.High ? 2
                    : 3,
                descending),

            // Orders without a due date come last in both directions.
            WorkOrderSort.DueDate => By(orders.OrderBy(order => order.DueDate == null), order => order.DueDate, descending),

            WorkOrderSort.CreatedAt => By(orders.OrderBy(order => 0), order => order.CreatedAt, descending),

            _ => orders.OrderBy(order => 0),
        };

        return By(sorted, order => order.Number, descending);
    }

    private static IOrderedQueryable<WorkOrder> By<TKey>(
        IOrderedQueryable<WorkOrder> orders, Expression<Func<WorkOrder, TKey>> key, bool descending) =>
        descending ? orders.ThenByDescending(key) : orders.ThenBy(key);
}
