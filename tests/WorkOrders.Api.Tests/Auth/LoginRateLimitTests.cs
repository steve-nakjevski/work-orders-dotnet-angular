using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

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
    public async Task Each_address_has_its_own_limit()
    {
        await using var factory = fixture
            .CreateFactory(fixture.ConnectionString, settings: ("Login:AttemptsPerMinute", "2"))
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton<IStartupFilter, RemoteAddressFromHeader>()));
        using var first = ClientFrom(factory, "203.0.113.1");
        using var second = ClientFrom(factory, "203.0.113.2");
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var allowed = await first.LoginAsync("nobody@example.com", "Wrong-Pass-1");
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        using var overTheLimit = await first.LoginAsync("nobody@example.com", "Wrong-Pass-1");
        using var fromAnotherAddress = await second.LoginAsync("nobody@example.com", "Wrong-Pass-1");

        Assert.Equal(HttpStatusCode.TooManyRequests, overTheLimit.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, fromAnotherAddress.StatusCode);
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

    private static HttpClient ClientFrom(WebApplicationFactory<Program> factory, string address)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(RemoteAddressFromHeader.Header, address);
        return client;
    }

    /// <summary>The test server has no network connection, so a request has no address unless the test gives it one.</summary>
    private sealed class RemoteAddressFromHeader : IStartupFilter
    {
        public const string Header = "Test-Remote-Address";

        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse(context.Request.Headers[Header].ToString());
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
