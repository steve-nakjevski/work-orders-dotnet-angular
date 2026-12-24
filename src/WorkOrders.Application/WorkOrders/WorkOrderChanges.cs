using Microsoft.EntityFrameworkCore;
using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

/// <summary>
/// What every change of an order does around its own rule: find the order, compare the version,
/// save, and answer with the details. The handlers share it, so none of them can forget a step.
/// </summary>
public sealed class WorkOrderChanges(
    IAppDbContext db, ICurrentUser user, TimeProvider time, GetWorkOrderHandler details)
{
    public DateTimeOffset Now => time.GetUtcNow();

    /// <summary>
    /// The order with its lines, if the user may see it. The lines belong to it because the rules
    /// read them: Complete needs a labour line, and the last one of a Completed order must stay.
    /// </summary>
    public async Task<Result<WorkOrder>> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        var order = await db.WorkOrders
            .VisibleTo(user)
            .Include(order => order.Lines)
            .SingleOrDefaultAsync(order => order.Id == id, cancellationToken);

        return order is null ? RequestErrors.NotFound : order;
    }

    /// <summary>The same, for a change that sends the version the user saw.</summary>
    public async Task<Result<WorkOrder>> FindAsync(Guid id, int version, CancellationToken cancellationToken)
    {
        var found = await FindAsync(id, cancellationToken);
        if (!found.IsSuccess)
        {
            return found;
        }

        return found.Value.Version == version ? found : WorkOrderErrors.StaleVersion;
    }

    /// <summary>The logged-in user as the order knows them, to ask the order what they may do.</summary>
    public Task<User> ActorAsync(CancellationToken cancellationToken) =>
        db.Users.AsNoTracking().SingleAsync(person => person.Id == user.Id, cancellationToken);

    /// <summary>
    /// Two requests can both pass the comparison above before either one saves. Then the database
    /// stops the second one, because the update asks for the version that was loaded.
    /// </summary>
    public async Task<Result<WorkOrderResponse>> SaveAsync(WorkOrder order, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return WorkOrderErrors.StaleVersion;
        }

        return await details.HandleAsync(order.Id, cancellationToken);
    }
}
