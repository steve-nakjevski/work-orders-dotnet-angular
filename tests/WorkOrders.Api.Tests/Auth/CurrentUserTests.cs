using System.Net;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.Auth;

public sealed class CurrentUserTests(ApiFixture fixture)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Returns_401_and_no_redirect_when_not_logged_in()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync("/api/auth/me", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal("auth.not_logged_in", await response.ReadCodeAsync());
    }

    [Theory]
    [InlineData(Role.Manager, "manager")]
    [InlineData(Role.Technician, "technician")]
    public async Task Returns_the_logged_in_user(Role role, string roleInJson)
    {
        var login = await TestLogin.CreateAsync(fixture, role);
        using var client = fixture.CreateClient();
        await client.LoginAsync(login);

        using var response = await client.GetAsync("/api/auth/me", Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal(login.Id, body.GetProperty("id").GetGuid());
        Assert.Equal("Nina Vogel", body.GetProperty("displayName").GetString());
        Assert.Equal(roleInJson, body.GetProperty("role").GetString());
    }

    [Fact]
    public async Task One_browser_does_not_log_in_another()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Manager);
        using var loggedIn = fixture.CreateClient();
        using var other = fixture.CreateClient();
        await loggedIn.LoginAsync(login);

        using var response = await other.GetAsync("/api/auth/me", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
