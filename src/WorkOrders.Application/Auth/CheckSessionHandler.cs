using Microsoft.EntityFrameworkCore;
using WorkOrders.Domain;

namespace WorkOrders.Application.Auth;

/// <summary>
/// Answers whether a login cookie is still good. The rule itself is in <see cref="User.CanKeepSession"/>.
/// </summary>
public sealed class CheckSessionHandler(IAppDbContext db)
{
    public async Task<bool> HandleAsync(Guid userId, Role roleAtLogin, CancellationToken cancellationToken)
    {
        var user = await db.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);

        return user is not null && user.CanKeepSession(roleAtLogin);
    }
}
