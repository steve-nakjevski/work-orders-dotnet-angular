using Microsoft.EntityFrameworkCore;
using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

public sealed class GetWorkOrderHandler(IAppDbContext db, ICurrentUser user, CompanyTime companyTime)
{
    public async Task<Result<WorkOrderResponse>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        // The whole order is loaded, not projected, because the totals and the allowed actions
        // are rules of the entity and should not be written a second time as a query.
        var order = await db.WorkOrders
            .AsNoTracking()
            .VisibleTo(user)
            .Include(order => order.Lines)
            .Include(order => order.Notes)
            .Include(order => order.History)
            .SingleOrDefaultAsync(order => order.Id == id, cancellationToken);
        if (order is null)
        {
            return RequestErrors.NotFound;
        }

        var customer = await db.Customers
            .AsNoTracking()
            .SingleAsync(customer => customer.Id == order.CustomerId, cancellationToken);

        // One query for everyone the page names, and for the reader, whom the order asks what they may do.
        var userIds = order.History
            .SelectMany(row => new[] { row.FromTechnicianId, row.ToTechnicianId, row.ChangedBy })
            .Concat(order.Notes.Select(note => (Guid?)note.AuthorId))
            .Append(order.AssignedTechnicianId)
            .Append(order.CreatedBy)
            .Append(user.Id)
            .OfType<Guid>()
            .Distinct()
            .ToList();
        var users = await db.Users
            .AsNoTracking()
            .Where(person => userIds.Contains(person.Id))
            .ToDictionaryAsync(person => person.Id, cancellationToken);

        string? NameOf(Guid? userId) => userId is { } given ? users[given].DisplayName : null;

        return new WorkOrderResponse(
            order.Id,
            WorkOrderNumber.Format(order.Number),
            order.Title,
            order.Description,
            order.Appliance,
            order.Priority,
            order.Status,
            order.DueDate,
            order.IsOverdue(companyTime.Today),
            order.CreatedAt,
            users[order.CreatedBy].DisplayName,
            order.CompletedAt,
            order.Version,
            new WorkOrderCustomer(
                customer.Id,
                customer.Name,
                customer.Phone,
                user.Role == Role.Manager ? customer.Email : null,
                customer.Address,
                customer.IsArchived),
            order.AssignedTechnicianId is { } technicianId
                ? new WorkOrderTechnician(technicianId, users[technicianId].DisplayName)
                : null,
            [.. order.Lines
                .OrderBy(line => line.Id)
                .Select(line => new WorkOrderLineResponse(
                    line.Id, line.Kind, line.Description, line.Quantity, line.UnitPrice, line.Total))],
            order.LabourTotal,
            order.PartsTotal,
            order.Total,
            [.. order.Notes
                .OrderBy(note => note.CreatedAt)
                .ThenBy(note => note.Id)
                .Select(note => new WorkOrderNoteResponse(
                    note.Id, note.Text, users[note.AuthorId].DisplayName, note.CreatedAt))],
            [.. order.History
                .OrderBy(row => row.ChangedAt)
                .ThenBy(row => row.Id)
                .Select(row => new WorkOrderHistoryResponse(
                    row.Id,
                    row.Action,
                    row.FromStatus,
                    row.ToStatus,
                    NameOf(row.FromTechnicianId),
                    NameOf(row.ToTechnicianId),
                    row.Comment,
                    users[row.ChangedBy].DisplayName,
                    row.ChangedAt))],
            order.AllowedActions(users[user.Id]));
    }
}
