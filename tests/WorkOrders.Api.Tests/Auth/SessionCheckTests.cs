using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Domain;
using WorkOrders.Infrastructure.Persistence;

namespace WorkOrders.Api.Tests.Auth;

/// <summary>The cookie is checked against the user in the database on every request that needs a login.</summary>
public sealed class SessionCheckTests(ApiFixture fixture)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_user_who_is_deactivated_after_the_login_gets_401_and_loses_the_cookie()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Technician);
        using var client = fixture.CreateClient();
        await client.LoginAsync(login);
        await ChangeUserAsync(login, users => users.ExecuteUpdateAsync(
            set => set.SetProperty(user => user.IsActive, false), Cancellation));

        using var response = await client.GetAsync("/api/auth/me", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("auth.not_logged_in", await response.ReadCodeAsync());
        Assert.StartsWith("workorders.auth=;", AuthClient.SetCookie(response, "workorders.auth"));
    }

    [Theory]
    [InlineData(Role.Manager, Role.Technician)]
    [InlineData(Role.Technician, Role.Manager)]
    public async Task A_user_whose_role_changes_after_the_login_gets_401(Role atLogin, Role afterwards)
    {
        var login = await TestLogin.CreateAsync(fixture, atLogin);
        using var client = fixture.CreateClient();
        await client.LoginAsync(login);
        await ChangeUserAsync(login, users => users.ExecuteUpdateAsync(
            set => set.SetProperty(user => user.Role, afterwards), Cancellation));

        using var response = await client.GetAsync("/api/auth/me", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_user_who_no_longer_exists_gets_401()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Manager);
        using var client = fixture.CreateClient();
        await client.LoginAsync(login);
        await using (var scope = fixture.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Users.Where(account => account.Id == login.Id).ExecuteDeleteAsync(Cancellation);
            await db.DomainUsers.Where(user => user.Id == login.Id).ExecuteDeleteAsync(Cancellation);
        }

        using var response = await client.GetAsync("/api/auth/me", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_user_who_logs_in_again_after_the_change_is_accepted_with_the_new_role()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Technician);
        using var client = fixture.CreateClient();
        await client.LoginAsync(login);
        await ChangeUserAsync(login, users => users.ExecuteUpdateAsync(
            set => set.SetProperty(user => user.Role, Role.Manager), Cancellation));

        await client.LoginAsync(login);
        using var response = await client.GetAsync("/api/auth/me", Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("manager", (await response.ReadJsonAsync()).GetProperty("role").GetString());
    }

    // The health check allows anonymous access. A browser with a login cookie must get the same answer
    // as one without, also when the user can't be looked up.
    [Fact]
    public async Task The_health_check_answers_503_for_a_logged_in_user_when_the_database_is_gone()
    {
        const string database = "session_check_health";
        var connectionString = await fixture.CreateDatabaseAsync(database);
        await using var factory = fixture.CreateFactory(
            connectionString,
            settings: [("Login:AttemptsPerMinute", "100000"), ("SampleData:Enabled", "false")]);
        using var client = factory.CreateClient();
        TestLogin login;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            login = await TestLogin.CreateAsync(scope.ServiceProvider, Role.Manager);
        }

        await client.LoginAsync(login);
        using var before = await client.GetAsync("/api/auth/me", Cancellation);
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);

        await fixture.DropDatabaseAsync(database);
        using var response = await client.GetAsync("/api/health", Cancellation);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("Unhealthy", await response.Content.ReadAsStringAsync(Cancellation));
    }

    private async Task ChangeUserAsync(TestLogin login, Func<IQueryable<User>, Task> change)
    {
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await change(db.DomainUsers.Where(user => user.Id == login.Id));
    }
}
