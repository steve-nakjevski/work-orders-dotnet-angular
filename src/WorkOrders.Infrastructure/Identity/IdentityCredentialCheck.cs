using Microsoft.AspNetCore.Identity;
using WorkOrders.Application.Auth;

namespace WorkOrders.Infrastructure.Identity;

internal sealed class IdentityCredentialCheck(UserManager<LoginAccount> accounts) : ICredentialCheck
{
    // UserManager has no cancellation token on its methods, so the token is only checked at the start.
    public async Task<CredentialCheckResult> CheckAsync(string email, string password, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var account = await accounts.FindByEmailAsync(email);
        if (account is null)
        {
            // Hashing takes most of the time of a login. Without it, an unknown email
            // would answer faster than a known one and give away which emails exist.
            accounts.PasswordHasher.HashPassword(new LoginAccount(), password);
            return CredentialCheckResult.Wrong;
        }

        if (await accounts.IsLockedOutAsync(account))
        {
            return CredentialCheckResult.Locked;
        }

        if (!await accounts.CheckPasswordAsync(account, password))
        {
            // Counts the attempt and starts the lock when the limit is reached.
            await accounts.AccessFailedAsync(account);
            return CredentialCheckResult.Wrong;
        }

        await accounts.ResetAccessFailedCountAsync(account);
        return new CredentialCheckResult(CredentialOutcome.Ok, account.Id);
    }
}
