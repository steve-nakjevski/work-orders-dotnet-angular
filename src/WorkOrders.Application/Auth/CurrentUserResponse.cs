using WorkOrders.Domain;

namespace WorkOrders.Application.Auth;

public sealed record CurrentUserResponse(Guid Id, string DisplayName, Role Role);
