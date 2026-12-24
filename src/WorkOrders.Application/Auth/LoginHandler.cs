using Microsoft.EntityFrameworkCore;
using WorkOrders.Domain;

namespace WorkOrders.Application.Auth;

public sealed class LoginHandler(ICredentialCheck credentials, IAppDbContext db)
{
    /// <summary>The request must have passed <see cref="LoginRequest.Validate"/>.</summary>
    public async Task<Result<CurrentUserResponse>> HandleAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var check = await credentials.CheckAsync(request.Email!, request.Password!, cancellationToken);
        if (check.Outcome != CredentialOutcome.Ok)
        {
            return AuthErrors.InvalidCredentials;
        }

        var user = await db.Users
            .AsNoTracking()
            .Where(user => user.Id == check.UserId && user.IsActive)
            .Select(user => new CurrentUserResponse(user.Id, user.DisplayName, user.Role))
            .SingleOrDefaultAsync(cancellationToken);
        if (user is null)
        {
            return AuthErrors.InvalidCredentials;
        }

        return user;
    }
}
