using Microsoft.EntityFrameworkCore;
using WorkOrders.Domain;

namespace WorkOrders.Application.Auth;

public sealed class LoginHandler(ICredentialCheck credentials, IAppDbContext db)
{
    /// <summary>The validation filter has checked the request, so the email and the password are there.</summary>
    public async Task<Result<CurrentUserResponse>> HandleAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var check = await credentials.CheckAsync(request.Email!, request.Password!, cancellationToken);
        if (check.Outcome != CredentialOutcome.Ok)
        {
            return AuthErrors.InvalidCredentials;
        }

        var user = await db.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(user => user.Id == check.UserId, cancellationToken);
        if (user is null || !user.CanLogIn)
        {
            return AuthErrors.InvalidCredentials;
        }

        return new CurrentUserResponse(user.Id, user.DisplayName, user.Role);
    }
}
