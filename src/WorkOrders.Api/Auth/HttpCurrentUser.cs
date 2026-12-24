using System.Security.Claims;
using WorkOrders.Application;
using WorkOrders.Domain;

namespace WorkOrders.Api.Auth;

/// <summary>Reads the logged-in user from the claims in the cookie.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid Id => Guid.Parse(Claim(ClaimTypes.NameIdentifier));

    public Role Role => Enum.Parse<Role>(Claim(ClaimTypes.Role));

    private string Claim(string type) =>
        accessor.HttpContext?.User.FindFirstValue(type)
        ?? throw new InvalidOperationException("No user is logged in.");
}
