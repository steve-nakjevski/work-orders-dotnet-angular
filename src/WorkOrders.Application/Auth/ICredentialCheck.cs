namespace WorkOrders.Application.Auth;

public enum CredentialOutcome
{
    Ok,
    Wrong,
    Locked,
}

/// <param name="UserId">The user the email belongs to. Set only when the outcome is Ok.</param>
public sealed record CredentialCheckResult(CredentialOutcome Outcome, Guid UserId)
{
    public static readonly CredentialCheckResult Wrong = new(CredentialOutcome.Wrong, Guid.Empty);

    public static readonly CredentialCheckResult Locked = new(CredentialOutcome.Locked, Guid.Empty);
}

/// <summary>Checks an email and a password against the login accounts and counts failed attempts.</summary>
public interface ICredentialCheck
{
    Task<CredentialCheckResult> CheckAsync(string email, string password, CancellationToken cancellationToken);
}
