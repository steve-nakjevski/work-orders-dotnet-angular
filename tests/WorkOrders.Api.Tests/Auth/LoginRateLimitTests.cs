using System.Net;
using System.Net.Http.Json;

namespace WorkOrders.Api.Tests.Auth;

public sealed class LoginRateLimitTests(ApiFixture fixture)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_eleventh_attempt_in_a_minute_returns_429_with_retry_after()
    {
        // The shared API has a high limit, so the other login tests don't use it up.
        // This API is its own instance with the default of 10 per minute.
        await using var factory = fixture.CreateFactory(fixture.ConnectionString);
        using var client = factory.CreateClient();
        for (var attempt = 0; attempt < 10; attempt++)
        {
            using var allowed = await client.LoginAsync("nobody@example.com", "Wrong-Pass-1");
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        using var response = await client.LoginAsync("nobody@example.com", "Wrong-Pass-1");

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal("auth.too_many_attempts", await response.ReadCodeAsync());
        var retryAfter = response.Headers.RetryAfter?.Delta;
        Assert.NotNull(retryAfter);
        Assert.InRange(retryAfter.Value, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));
    }

    [Fact]
    public async Task The_limit_is_checked_before_the_antiforgery_token_and_the_request()
    {
        await using var factory = fixture.CreateFactory(
            fixture.ConnectionString, settings: ("Login:AttemptsPerMinute", "2"));
        using var client = factory.CreateClient();
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var allowed = await client.LoginAsync("nobody@example.com", "Wrong-Pass-1");
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        using var response = await client.PostAsJsonAsync("/api/auth/login", new { }, Cancellation);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
    }

    [Fact]
    public async Task Other_endpoints_are_not_limited()
    {
        await using var factory = fixture.CreateFactory(
            fixture.ConnectionString, settings: ("Login:AttemptsPerMinute", "1"));
        using var client = factory.CreateClient();

        for (var request = 0; request < 5; request++)
        {
            using var response = await client.GetAsync("/api/auth/antiforgery", Cancellation);
            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }
    }
}
