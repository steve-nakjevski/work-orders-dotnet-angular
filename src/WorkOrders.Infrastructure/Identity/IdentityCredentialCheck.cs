using Microsoft.AspNetCore.Identity;
using WorkOrders.Application.Auth;
using WorkOrders.Infrastructure.Persistence;

namespace WorkOrders.Infrastructure.Identity;

internal sealed class IdentityCredentialCheck(UserManager<LoginAccount> accounts, AppDbContext db) : ICredentialCheck
{
    private const int MaxTriesToCount = 10;

    // UserManager has no cancellation token on its methods, so the token is checked at the start
    // and used only where this class talks to the database itself.
    public async Task<CredentialCheckResult> CheckAsync(string email, string password, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var account = await accounts.FindByEmailAsync(email);
        if (account is null)
        {
            SpendTheTimeOfAPasswordCheck(password);
            return CredentialCheckResult.Wrong;
        }

        if (await accounts.IsLockedOutAsync(account))
        {
            SpendTheTimeOfAPasswordCheck(password);
            return CredentialCheckResult.Locked;
        }

        if (!await accounts.CheckPasswordAsync(account, password))
        {
            await CountFailedAttemptAsync(account, cancellationToken);
            return CredentialCheckResult.Wrong;
        }

        await accounts.ResetAccessFailedCountAsync(account);
        return new CredentialCheckResult(CredentialOutcome.Ok, account.Id);
    }

    /// <summary>
    /// Hashing takes most of the time of a login. Without this, an unknown email and a locked
    /// account would answer faster than a wrong password, and the time would give them away.
    /// </summary>
    private void SpendTheTimeOfAPasswordCheck(string password) =>
        accounts.PasswordHasher.HashPassword(new LoginAccount(), password);

    /// <summary>
    /// Adds one to the count and starts the lock when the limit is reached.
    /// When two wrong passwords arrive at the same moment, both read the same count and the
    /// second save is refused. Then the row is read again and counted again, so no attempt is lost.
    /// </summary>
    private async Task CountFailedAttemptAsync(LoginAccount account, CancellationToken cancellationToken)
    {
        for (var tries = 0; tries < MaxTriesToCount; tries++)
        {
            if ((await accounts.AccessFailedAsync(account)).Succeeded)
            {
                return;
            }

            await db.Entry(account).ReloadAsync(cancellationToken);
        }

        throw new InvalidOperationException("The failed login attempt could not be counted.");
    }
}
