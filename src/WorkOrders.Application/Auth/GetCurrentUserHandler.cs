using Microsoft.EntityFrameworkCore;

namespace WorkOrders.Application.Auth;

/// <summary>
/// The user is there: a request with a login is refused before it gets here when the user is gone.
/// </summary>
public sealed class GetCurrentUserHandler(ICurrentUser currentUser, IAppDbContext db)
{
    public async Task<CurrentUserResponse> HandleAsync(CancellationToken cancellationToken) =>
        await db.Users
            .AsNoTracking()
            .Where(user => user.Id == currentUser.Id)
            .Select(user => new CurrentUserResponse(user.Id, user.DisplayName, user.Role))
            .SingleAsync(cancellationToken);
}
