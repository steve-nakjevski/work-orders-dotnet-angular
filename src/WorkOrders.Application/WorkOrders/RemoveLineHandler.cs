using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

public sealed class RemoveLineHandler(WorkOrderChanges changes)
{
    public async Task<Result<WorkOrderResponse>> HandleAsync(
        Guid id, Guid lineId, RemoveLineRequest request, CancellationToken cancellationToken)
    {
        var found = await changes.FindAsync(id, request.Version!.Value, cancellationToken);
        if (!found.IsSuccess)
        {
            return found.Error;
        }

        var order = found.Value;
        var removed = order.RemoveLine(lineId, await changes.ActorAsync(cancellationToken));
        if (!removed.IsSuccess)
        {
            return removed.Error;
        }

        return await changes.SaveAsync(order, cancellationToken);
    }
}
