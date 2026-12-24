using Microsoft.AspNetCore.Identity;

namespace WorkOrders.Infrastructure.Identity;

/// <summary>
/// The login side of a user: email, password hash and lockout.
/// It has the same id as the Domain user, which holds the name, the role and the active flag.
/// </summary>
internal sealed class LoginAccount : IdentityUser<Guid>;
