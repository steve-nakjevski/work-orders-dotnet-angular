using WorkOrders.Application;
using WorkOrders.Domain;

namespace WorkOrders.Api.Auth;

/// <summary>Reads the logged-in user from the claims in the cookie.</summary>
internal sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public Guid Id => Session.UserId;

    public Role Role => Session.Role;

    private (Guid UserId, Role Role) Session =>
        SessionClaims.Read(accessor.HttpContext?.User)
        ?? throw new InvalidOperationException("No user is logged in.");
}
