using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

public sealed class UpdateLineHandler(WorkOrderChanges changes)
{
    public async Task<Result<WorkOrderResponse>> HandleAsync(
        Guid id, Guid lineId, UpdateLineRequest request, CancellationToken cancellationToken)
    {
        var found = await changes.FindAsync(id, request.Version!.Value, cancellationToken);
        if (!found.IsSuccess)
        {
            return found.Error;
        }

        var order = found.Value;
        var edited = order.EditLine(
            lineId,
            request.Description!.Trim(),
            request.Quantity!.Value,
            request.UnitPrice!.Value,
            await changes.ActorAsync(cancellationToken));
        if (!edited.IsSuccess)
        {
            return edited.Error;
        }

        return await changes.SaveAsync(order, cancellationToken);
    }
}
