using WorkOrders.Application.Validation;
using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

public sealed class ChangeStatusHandler(WorkOrderChanges changes)
{
    public async Task<Result<WorkOrderResponse>> HandleAsync(
        Guid id, ChangeStatusRequest request, CancellationToken cancellationToken)
    {
        var found = await changes.FindAsync(id, request.Version!.Value, cancellationToken);
        if (!found.IsSuccess)
        {
            return found.Error;
        }

        var order = found.Value;
        var changed = order.ChangeStatus(
            request.Action!.Value,
            Rules.TrimToNull(request.Comment),
            await changes.ActorAsync(cancellationToken),
            changes.Now);
        if (!changed.IsSuccess)
        {
            return changed.Error;
        }

        return await changes.SaveAsync(order, cancellationToken);
    }
}
