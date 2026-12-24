using WorkOrders.Application.Validation;

namespace WorkOrders.Application.Auth;

public sealed record LoginRequest(string? Email, string? Password) : IValidatedRequest
{
    // Identity hashes whatever it gets. A limit keeps a huge password from costing CPU time.
    public const int EmailMax = 254;
    public const int PasswordMax = 128;

    // The password is checked as it was typed. Spaces can be part of it.
    public Dictionary<string, string[]> Validate()
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(Email))
        {
            errors["email"] = ["Enter your email."];
        }
        else if (Email.Length > EmailMax)
        {
            errors["email"] = [$"The email can have up to {EmailMax} characters."];
        }

        if (string.IsNullOrEmpty(Password))
        {
            errors["password"] = ["Enter your password."];
        }
        else if (Password.Length > PasswordMax)
        {
            errors["password"] = [$"The password can have up to {PasswordMax} characters."];
        }

        return errors;
    }
}
