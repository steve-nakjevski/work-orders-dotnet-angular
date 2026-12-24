using System.Net;

namespace WorkOrders.Api.Tests.Auth;

public sealed class AntiforgeryTests(ApiFixture fixture)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Issues_a_token_without_a_login()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync("/api/auth/antiforgery", Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(string.IsNullOrEmpty(AuthClient.CookieValue(response, AuthClient.TokenCookie)));
    }

    // Angular reads this cookie and sends its value back in a header, so it must not be HttpOnly.
    // Its partner cookie, which the server compares it with, is.
    [Fact]
    public async Task Scripts_can_read_the_token_cookie_but_not_its_partner()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync("/api/auth/antiforgery", Cancellation);

        var token = AuthClient.SetCookie(response, AuthClient.TokenCookie)!.ToLowerInvariant();
        var partner = AuthClient.SetCookie(response, "workorders.antiforgery")!.ToLowerInvariant();
        Assert.DoesNotContain("httponly", token);
        Assert.Contains("; samesite=strict", token);
        Assert.Contains("; httponly", partner);
        Assert.Contains("; samesite=strict", partner);
    }

    [Fact]
    public async Task A_made_up_token_is_refused()
    {
        using var client = fixture.CreateClient();
        await client.GetAntiforgeryTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login");
        request.Headers.Add(AuthClient.TokenHeader, "made-up");

        using var response = await client.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("antiforgery.invalid", await response.ReadCodeAsync());
    }
}
