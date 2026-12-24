using Microsoft.EntityFrameworkCore;
using WorkOrders.Application.Validation;
using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

public sealed class UpdateWorkOrderHandler(IAppDbContext db, WorkOrderChanges changes)
{
    public async Task<Result<WorkOrderResponse>> HandleAsync(
        Guid id, UpdateWorkOrderRequest request, CancellationToken cancellationToken)
    {
        var found = await changes.FindAsync(id, request.Version!.Value, cancellationToken);
        if (!found.IsSuccess)
        {
            return found.Error;
        }

        var customer = await db.Customers
            .AsNoTracking()
            .SingleOrDefaultAsync(customer => customer.Id == request.CustomerId, cancellationToken);
        if (customer is null)
        {
            return RequestErrors.UnknownCustomer;
        }

        var order = found.Value;
        var actor = await changes.ActorAsync(cancellationToken);

        // The customer comes first. When the order refuses it, the details are still untouched.
        var customerChanged = order.ChangeCustomer(customer, actor);
        if (!customerChanged.IsSuccess)
        {
            return customerChanged.Error;
        }

        var edited = order.EditDetails(
            request.Title!.Trim(),
            Rules.TrimToNull(request.Description),
            request.Appliance!.Trim(),
            request.Priority!.Value,
            request.DueDate,
            actor);
        if (!edited.IsSuccess)
        {
            return edited.Error;
        }

        return await changes.SaveAsync(order, cancellationToken);
    }
}
