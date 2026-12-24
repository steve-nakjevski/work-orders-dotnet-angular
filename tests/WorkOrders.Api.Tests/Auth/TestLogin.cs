using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Domain;
using WorkOrders.Infrastructure.Identity;
using WorkOrders.Infrastructure.Persistence;

namespace WorkOrders.Api.Tests.Auth;

/// <summary>A user with a login account, made for one test, so tests don't lock each other out.</summary>
internal sealed record TestLogin(Guid Id, string Email, string Password, string DisplayName, Role Role)
{
    public const string DefaultName = "Nina Vogel";

    /// <summary>The same user as a domain object, to create and assign orders with.</summary>
    public User User => new(Id, DisplayName, Role, isActive: true);

    public static async Task<TestLogin> CreateAsync(
        ApiFixture fixture, Role role, bool isActive = true, string displayName = DefaultName)
    {
        await using var scope = fixture.CreateScope();
        return await CreateAsync(scope.ServiceProvider, role, isActive, displayName);
    }

    public static async Task<TestLogin> CreateAsync(
        IServiceProvider services, Role role, bool isActive = true, string displayName = DefaultName)
    {
        var id = Guid.CreateVersion7();
        var login = new TestLogin(id, $"{id:N}@example.com", "Right-Pass-1", displayName, role);

        var db = services.GetRequiredService<AppDbContext>();
        db.DomainUsers.Add(new User(id, login.DisplayName, role, isActive));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var accounts = services.GetRequiredService<UserManager<LoginAccount>>();
        var created = await accounts.CreateAsync(
            new LoginAccount { Id = id, UserName = login.Email, Email = login.Email }, login.Password);
        Assert.True(created.Succeeded, string.Join(" ", created.Errors.Select(error => error.Description)));

        return login;
    }
}
