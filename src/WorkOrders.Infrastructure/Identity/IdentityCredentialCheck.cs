using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using WorkOrders.Application.Auth;
using WorkOrders.Infrastructure.Persistence;

namespace WorkOrders.Infrastructure.Identity;

internal sealed partial class IdentityCredentialCheck(
    UserManager<LoginAccount> accounts, AppDbContext db, ILogger<IdentityCredentialCheck> logger) : ICredentialCheck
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

        // UserManager takes the time for the lock from the TimeProvider that the app registers,
        // so the lock follows the same clock as the rest of the app.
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

        // The result is not checked on purpose. This save is refused only when another login changed
        // the same account at the same moment. The password was right, so this login goes on,
        // and the count is set back by the next right password.
        await accounts.ResetAccessFailedCountAsync(account);
        return new CredentialCheckResult(CredentialOutcome.Ok, account.Id);
    }

    /// <summary>
    /// Hashing takes most of the time of a login. Without this, an unknown email and a locked account
    /// would answer much faster than a wrong password. The gap is smaller now, not gone:
    /// a wrong password also writes the new count to the database, and these two cases don't.
    /// </summary>
    private void SpendTheTimeOfAPasswordCheck(string password) =>
        accounts.PasswordHasher.HashPassword(new LoginAccount(), password);

    /// <summary>
    /// Adds one to the count and starts the lock when the limit is reached.
    /// It is a loop because Identity saves the account only if nobody changed it since it was read.
    /// When two wrong passwords arrive at the same moment, both read the same count and the
    /// second save is refused. Then the row is read again and counted again, so no attempt is lost.
    /// Identity has no method that adds one in a single statement.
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

        // So many attempts at once that this one lost every time. The others were counted,
        // and the answer is the same wrong password either way.
        LogAttemptNotCounted(account.Id, MaxTriesToCount);
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "A failed login attempt for account {AccountId} was not counted after {Tries} tries.")]
    private partial void LogAttemptNotCounted(Guid accountId, int tries);
}
