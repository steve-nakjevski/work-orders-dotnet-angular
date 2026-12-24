using Microsoft.EntityFrameworkCore;
using WorkOrders.Application.Validation;
using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

public sealed class CreateWorkOrderHandler(IAppDbContext db, WorkOrderChanges changes)
{
    public async Task<Result<WorkOrderResponse>> HandleAsync(
        CreateWorkOrderRequest request, CancellationToken cancellationToken)
    {
        var customer = await db.Customers
            .AsNoTracking()
            .SingleOrDefaultAsync(customer => customer.Id == request.CustomerId, cancellationToken);
        if (customer is null)
        {
            return RequestErrors.UnknownCustomer;
        }

        var created = WorkOrder.Create(
            customer,
            request.Title!.Trim(),
            Rules.TrimToNull(request.Description),
            request.Appliance!.Trim(),
            request.Priority!.Value,
            request.DueDate,
            await changes.ActorAsync(cancellationToken),
            changes.Now);
        if (!created.IsSuccess)
        {
            return created.Error;
        }

        db.WorkOrders.Add(created.Value);
        return await changes.SaveAsync(created.Value, cancellationToken);
    }
}
