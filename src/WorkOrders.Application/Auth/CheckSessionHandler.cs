using Microsoft.EntityFrameworkCore;
using WorkOrders.Domain;

namespace WorkOrders.Application.Auth;

/// <summary>
/// Answers whether a login cookie is still good: the user exists, is active and has the role the cookie says.
/// </summary>
public sealed class CheckSessionHandler(IAppDbContext db)
{
    public async Task<bool> HandleAsync(Guid userId, Role role, CancellationToken cancellationToken) =>
        await db.Users
            .AsNoTracking()
            .AnyAsync(user => user.Id == userId && user.IsActive && user.Role == role, cancellationToken);
}
