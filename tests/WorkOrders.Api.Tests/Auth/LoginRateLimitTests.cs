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

    // Anyone can write this header. If the app believed it, each attempt would look like a new address.
    [Fact]
    public async Task A_made_up_forwarded_address_does_not_get_around_the_limit()
    {
        await using var factory = ApiWithLimitOfTwo();
        using var client = ClientFrom(factory, "203.0.113.1");

        using var first = await LoginForwardedForAsync(client, "198.51.100.1");
        using var second = await LoginForwardedForAsync(client, "198.51.100.2");
        using var third = await LoginForwardedForAsync(client, "198.51.100.3");

        Assert.Equal(HttpStatusCode.Unauthorized, first.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
    }

    [Fact]
    public async Task Behind_a_named_proxy_each_forwarded_address_has_its_own_limit()
    {
        await using var factory = ApiWithLimitOfTwo(("ForwardedHeaders:KnownProxies:0", "10.0.0.5"));
        using var proxy = ClientFrom(factory, "10.0.0.5");
        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var allowed = await LoginForwardedForAsync(proxy, "198.51.100.1");
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        using var overTheLimit = await LoginForwardedForAsync(proxy, "198.51.100.1");
        using var anotherVisitor = await LoginForwardedForAsync(proxy, "198.51.100.2");

        Assert.Equal(HttpStatusCode.TooManyRequests, overTheLimit.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anotherVisitor.StatusCode);
    }

    [Fact]
    public async Task The_forwarded_address_counts_only_when_the_named_proxy_sends_it()
    {
        await using var factory = ApiWithLimitOfTwo(("ForwardedHeaders:KnownProxies:0", "10.0.0.5"));
        using var client = ClientFrom(factory, "203.0.113.1");

        using var first = await LoginForwardedForAsync(client, "198.51.100.1");
        using var second = await LoginForwardedForAsync(client, "198.51.100.2");
        using var third = await LoginForwardedForAsync(client, "198.51.100.3");

        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
    }

    // A visitor can put addresses into the header before the proxy adds the real one at the end.
    [Fact]
    public async Task Addresses_a_visitor_wrote_before_the_one_from_the_proxy_are_ignored()
    {
        await using var factory = ApiWithLimitOfTwo(("ForwardedHeaders:KnownProxies:0", "10.0.0.5"));
        using var proxy = ClientFrom(factory, "10.0.0.5");

        using var first = await LoginForwardedForAsync(proxy, "192.0.2.1, 198.51.100.1");
        using var second = await LoginForwardedForAsync(proxy, "192.0.2.2, 198.51.100.1");
        using var third = await LoginForwardedForAsync(proxy, "192.0.2.3, 198.51.100.1");

        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
    }

    [Fact]
    public void A_proxy_setting_that_is_not_an_address_stops_the_start()
    {
        using var factory = fixture.CreateFactory(
            fixture.ConnectionString, settings: ("ForwardedHeaders:KnownProxies:0", "my-proxy"));

        var error = Assert.Throws<InvalidOperationException>(() => factory.Server);

        Assert.Contains("ForwardedHeaders:KnownProxies", error.Message);
    }

    private WebApplicationFactory<Program> ApiWithLimitOfTwo(params (string Key, string Value)[] settings) =>
        fixture
            .CreateFactory(fixture.ConnectionString, settings: [("Login:AttemptsPerMinute", "2"), .. settings])
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton<IStartupFilter, RemoteAddressFromHeader>()));

    private static async Task<HttpResponseMessage> LoginForwardedForAsync(HttpClient client, string forwardedFor)
    {
        client.DefaultRequestHeaders.Remove("X-Forwarded-For");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", forwardedFor);
        return await client.LoginAsync("nobody@example.com", "Wrong-Pass-1");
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
