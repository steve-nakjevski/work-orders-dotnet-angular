using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

public sealed class AddLineHandler(WorkOrderChanges changes)
{
    public async Task<Result<WorkOrderResponse>> HandleAsync(
        Guid id, AddLineRequest request, CancellationToken cancellationToken)
    {
        var found = await changes.FindAsync(id, request.Version!.Value, cancellationToken);
        if (!found.IsSuccess)
        {
            return found.Error;
        }

        var order = found.Value;
        var added = order.AddLine(
            request.Kind!.Value,
            request.Description!.Trim(),
            request.Quantity!.Value,
            request.UnitPrice!.Value,
            await changes.ActorAsync(cancellationToken));
        if (!added.IsSuccess)
        {
            return added.Error;
        }

        return await changes.SaveAsync(order, cancellationToken);
    }
}
