namespace WorkOrders.Domain;

public sealed class User(Guid id, string displayName, Role role, bool isActive)
{
    public Guid Id { get; private set; } = id;

    public string DisplayName { get; private set; } = displayName;

    public Role Role { get; private set; } = role;

    public bool IsActive { get; private set; } = isActive;
}
