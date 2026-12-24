using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using WorkOrders.Application.Auth;
using WorkOrders.Domain;

namespace WorkOrders.Api.Auth;

/// <summary>What the login cookie holds: who the user is and the role. Written and read only here.</summary>
internal static class SessionClaims
{
    public static ClaimsPrincipal ToPrincipal(this CurrentUserResponse user) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Role, user.Role.ToString()),
            ],
            CookieAuthenticationDefaults.AuthenticationScheme));

    /// <summary>Null when nobody is logged in or the cookie doesn't hold both values.</summary>
    public static (Guid UserId, Role Role)? Read(ClaimsPrincipal? principal) =>
        Guid.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)
        && Enum.TryParse<Role>(principal?.FindFirstValue(ClaimTypes.Role), out var role)
            ? (userId, role)
            : null;
}
