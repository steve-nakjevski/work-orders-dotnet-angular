using WorkOrders.Domain;

namespace WorkOrders.Application;

/// <summary>The logged-in user of the current request.</summary>
public interface ICurrentUser
{
    Guid Id { get; }

    Role Role { get; }
}
