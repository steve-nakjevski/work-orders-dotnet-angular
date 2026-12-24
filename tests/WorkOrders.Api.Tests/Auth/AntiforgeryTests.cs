using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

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

    // The login cookie has the same two tests in LoginTests.
    [Fact]
    public async Task Both_token_cookies_are_always_secure_outside_development_and_demo()
    {
        await using var factory = fixture.CreateFactory(fixture.ConnectionString, environment: "Production");
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        using var response = await client.GetAsync("/api/auth/antiforgery", Cancellation);

        Assert.Contains("; secure", AuthClient.SetCookie(response, AuthClient.TokenCookie)?.ToLowerInvariant());
        Assert.Contains("; secure", AuthClient.SetCookie(response, "workorders.antiforgery")?.ToLowerInvariant());
    }

    [Fact]
    public async Task Both_token_cookies_follow_the_request_in_development()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync("/api/auth/antiforgery", Cancellation);

        Assert.DoesNotContain("; secure", AuthClient.SetCookie(response, AuthClient.TokenCookie)?.ToLowerInvariant());
        Assert.DoesNotContain("; secure", AuthClient.SetCookie(response, "workorders.antiforgery")?.ToLowerInvariant());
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
