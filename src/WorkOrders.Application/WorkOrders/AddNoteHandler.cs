using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

public sealed class AddNoteHandler(WorkOrderChanges changes)
{
    /// <summary>A note sends no version. It can't overwrite anything, so it is also saved after someone else's change.</summary>
    public async Task<Result<WorkOrderResponse>> HandleAsync(
        Guid id, AddNoteRequest request, CancellationToken cancellationToken)
    {
        var found = await changes.FindAsync(id, cancellationToken);
        if (!found.IsSuccess)
        {
            return found.Error;
        }

        var order = found.Value;
        var added = order.AddNote(request.Text!.Trim(), await changes.ActorAsync(cancellationToken), changes.Now);
        if (!added.IsSuccess)
        {
            return added.Error;
        }

        return await changes.SaveAsync(order, cancellationToken);
    }
}
