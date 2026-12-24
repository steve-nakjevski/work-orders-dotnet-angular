using Microsoft.EntityFrameworkCore;
using WorkOrders.Domain;

namespace WorkOrders.Application.Technicians;

/// <summary>The technicians a manager can assign an order to.</summary>
public sealed class GetTechniciansHandler(IAppDbContext db)
{
    public async Task<List<TechnicianResponse>> HandleAsync(CancellationToken cancellationToken) =>
        await db.Users
            .AsNoTracking()
            .Where(user => user.Role == Role.Technician && user.IsActive)
            .OrderBy(user => user.DisplayName)
            .ThenBy(user => user.Id)
            .Select(user => new TechnicianResponse(user.Id, user.DisplayName))
            .ToListAsync(cancellationToken);
}
