using Microsoft.EntityFrameworkCore;

namespace WorkOrders.Application.Auth;

public sealed class GetCurrentUserHandler(ICurrentUser currentUser, IAppDbContext db)
{
    public async Task<CurrentUserResponse?> HandleAsync(CancellationToken cancellationToken) =>
        await db.Users
            .AsNoTracking()
            .Where(user => user.Id == currentUser.Id)
            .Select(user => new CurrentUserResponse(user.Id, user.DisplayName, user.Role))
            .SingleOrDefaultAsync(cancellationToken);
}
