using WorkOrders.Domain;

namespace WorkOrders.Application.Auth;

public static class AuthErrors
{
    /// <summary>
    /// One answer for a wrong email, a wrong password, a locked account and an inactive user,
    /// so the login page can't be used to find out which emails exist.
    /// </summary>
    public static readonly Error InvalidCredentials =
        new("auth.invalid_credentials", "The email or the password is wrong.");
}
