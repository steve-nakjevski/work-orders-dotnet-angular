using System.Net;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.Auth;

public sealed class LogoutTests(ApiFixture fixture)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Returns_401_when_not_logged_in_also_without_a_token()
    {
        using var client = fixture.CreateClient();

        using var response = await client.PostAsync("/api/auth/logout", null, Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Returns_400_without_the_antiforgery_token_and_stays_logged_in()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Technician);
        using var client = fixture.CreateClient();
        await client.LoginAsync(login);

        using var response = await client.PostAsync("/api/auth/logout", null, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("antiforgery.invalid", await response.ReadCodeAsync());
        using var me = await client.GetAsync("/api/auth/me", Cancellation);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    // The token belongs to the user. That is why the Angular app asks for a new one after login and logout.
    [Fact]
    public async Task A_token_from_before_the_login_is_refused_after_it()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Technician);
        using var client = fixture.CreateClient();
        var tokenFromBefore = await client.GetAntiforgeryTokenAsync();
        await client.LoginAsync(login);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/logout");
        request.Headers.Add(AuthClient.TokenHeader, tokenFromBefore);

        using var response = await client.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("antiforgery.invalid", await response.ReadCodeAsync());
    }

    [Fact]
    public async Task Logs_out_and_the_next_request_is_not_logged_in()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Technician);
        using var client = fixture.CreateClient();
        await client.LoginAsync(login);

        using var response = await client.PostWithTokenAsync("/api/auth/logout");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var me = await client.GetAsync("/api/auth/me", Cancellation);
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
    }
}
