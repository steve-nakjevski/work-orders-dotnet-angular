using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

public static class WorkOrderQueries
{
    /// <summary>
    /// A technician works only with the orders assigned to them. Every read and every change of an order
    /// starts here, so the limit is part of the SQL and an order of someone else is simply not found.
    /// </summary>
    public static IQueryable<WorkOrder> VisibleTo(this IQueryable<WorkOrder> orders, ICurrentUser user)
    {
        if (user.Role != Role.Technician)
        {
            return orders;
        }

        var technicianId = user.Id;
        return orders.Where(order => order.AssignedTechnicianId == technicianId);
    }
}
