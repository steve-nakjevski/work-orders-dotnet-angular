using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Domain;
using WorkOrders.Infrastructure.Identity;

namespace WorkOrders.Api.Tests.Auth;

public sealed class LockoutTests(ApiFixture fixture)
{
    private const string WrongPassword = "Wrong-Pass-1";

    [Fact]
    public async Task Four_wrong_passwords_do_not_lock_the_account()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Technician);
        using var client = fixture.CreateClient();
        await FailAsync(client, login, times: 4);

        using var response = await client.LoginAsync(login.Email, login.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_for_the_right_password_too()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Technician);
        using var client = fixture.CreateClient();
        await FailAsync(client, login, times: 5);

        using var response = await client.LoginAsync(login.Email, login.Password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("auth.invalid_credentials", await response.ReadCodeAsync());
    }

    [Fact]
    public async Task The_lock_ends_15_minutes_after_the_fifth_wrong_password()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Technician);
        using var client = fixture.CreateClient();
        var before = DateTimeOffset.UtcNow;
        await FailAsync(client, login, times: 5);
        var after = DateTimeOffset.UtcNow;

        var lockEnd = await ReadLockEndAsync(login);

        Assert.NotNull(lockEnd);
        Assert.InRange(lockEnd.Value, before.AddMinutes(15), after.AddMinutes(15));
    }

    [Fact]
    public async Task The_login_works_again_when_the_lock_end_has_passed()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Technician);
        using var client = fixture.CreateClient();
        await FailAsync(client, login, times: 5);
        await SetLockEndAsync(login, DateTimeOffset.UtcNow.AddSeconds(-1));

        using var response = await client.LoginAsync(login.Email, login.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_passwords_sent_at_the_same_moment_are_all_counted()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Technician);
        var clients = Enumerable.Range(0, 5).Select(_ => fixture.CreateClient()).ToList();

        var responses = await Task.WhenAll(clients.Select(client => client.LoginAsync(login.Email, WrongPassword)));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode));
        Assert.NotNull(await ReadLockEndAsync(login));
        clients.ForEach(client => client.Dispose());
    }

    // Counting gives up after some tries. That is still a wrong password, not a server error.
    [Fact]
    public async Task Many_wrong_passwords_at_the_same_moment_all_get_401()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Technician);
        var clients = Enumerable.Range(0, 40).Select(_ => fixture.CreateClient()).ToList();

        var responses = await Task.WhenAll(clients.Select(client => client.LoginAsync(login.Email, WrongPassword)));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode));
        clients.ForEach(client => client.Dispose());
    }

    [Fact]
    public async Task The_number_of_tries_and_the_length_of_the_lock_come_from_the_settings()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Technician);
        await using var factory = fixture.CreateFactory(
            fixture.ConnectionString,
            settings:
            [
                ("Login:MaxFailedAttempts", "2"),
                ("Login:LockoutMinutes", "30"),
                ("Login:AttemptsPerMinute", "100000"),
                ("SampleData:Enabled", "false"),
            ]);
        using var client = factory.CreateClient();
        var before = DateTimeOffset.UtcNow;
        await FailAsync(client, login, times: 2);
        var after = DateTimeOffset.UtcNow;

        using var response = await client.LoginAsync(login.Email, login.Password);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var lockEnd = await ReadLockEndAsync(login);
        Assert.NotNull(lockEnd);
        Assert.InRange(lockEnd.Value, before.AddMinutes(30), after.AddMinutes(30));
    }

    [Fact]
    public async Task A_successful_login_starts_the_count_again()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Technician);
        using var client = fixture.CreateClient();
        await FailAsync(client, login, times: 4);
        using var success = await client.LoginAsync(login.Email, login.Password);
        Assert.Equal(HttpStatusCode.OK, success.StatusCode);
        await FailAsync(client, login, times: 4);

        using var response = await client.LoginAsync(login.Email, login.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task FailAsync(HttpClient client, TestLogin login, int times)
    {
        for (var attempt = 0; attempt < times; attempt++)
        {
            using var response = await client.LoginAsync(login.Email, WrongPassword);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    private async Task<DateTimeOffset?> ReadLockEndAsync(TestLogin login)
    {
        await using var scope = fixture.CreateScope();
        var accounts = scope.ServiceProvider.GetRequiredService<UserManager<LoginAccount>>();
        var account = await accounts.FindByIdAsync(login.Id.ToString());
        return account!.LockoutEnd;
    }

    private async Task SetLockEndAsync(TestLogin login, DateTimeOffset lockEnd)
    {
        await using var scope = fixture.CreateScope();
        var accounts = scope.ServiceProvider.GetRequiredService<UserManager<LoginAccount>>();
        var account = await accounts.FindByIdAsync(login.Id.ToString());
        Assert.True((await accounts.SetLockoutEndDateAsync(account!, lockEnd)).Succeeded);
    }
}
