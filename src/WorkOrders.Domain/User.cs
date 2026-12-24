namespace WorkOrders.Domain;

public sealed class User(Guid id, string displayName, Role role, bool isActive)
{
    public Guid Id { get; private set; } = id;

    public string DisplayName { get; private set; } = displayName;

    public Role Role { get; private set; } = role;

    public bool IsActive { get; private set; } = isActive;

    public bool CanLogIn => IsActive;

    /// <summary>
    /// The login cookie keeps the role for hours. The session is good only while the user
    /// may still log in and has the role the cookie was made with.
    /// </summary>
    public bool CanKeepSession(Role roleAtLogin) => CanLogIn && Role == roleAtLogin;
}
