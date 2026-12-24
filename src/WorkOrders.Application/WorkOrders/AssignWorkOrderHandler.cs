using Microsoft.EntityFrameworkCore;
using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

public sealed class AssignWorkOrderHandler(IAppDbContext db, WorkOrderChanges changes)
{
    public async Task<Result<WorkOrderResponse>> HandleAsync(
        Guid id, AssignWorkOrderRequest request, CancellationToken cancellationToken)
    {
        var found = await changes.FindAsync(id, request.Version!.Value, cancellationToken);
        if (!found.IsSuccess)
        {
            return found.Error;
        }

        var order = found.Value;
        var actor = await changes.ActorAsync(cancellationToken);

        Result changed;
        if (request.TechnicianId is null)
        {
            changed = order.Unassign(actor, changes.Now);
        }
        else
        {
            var technician = await db.Users
                .AsNoTracking()
                .SingleOrDefaultAsync(person => person.Id == request.TechnicianId, cancellationToken);
            if (technician is null)
            {
                return RequestErrors.UnknownTechnician;
            }

            changed = order.Assign(technician, actor, changes.Now);
        }

        if (!changed.IsSuccess)
        {
            return changed.Error;
        }

        return await changes.SaveAsync(order, cancellationToken);
    }
}
