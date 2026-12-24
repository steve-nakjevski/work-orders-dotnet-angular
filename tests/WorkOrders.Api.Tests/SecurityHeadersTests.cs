using System.Net;

namespace WorkOrders.Api.Tests;

public sealed class SecurityHeadersTests(ApiWithWebApp api, ApiFixture fixture) : IClassFixture<ApiWithWebApp>
{
    private const string Policy =
        "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; object-src 'none'; "
        + "base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/", HttpStatusCode.OK)]
    [InlineData("/work-orders", HttpStatusCode.OK)]
    [InlineData("/main-ABCD1234.js", HttpStatusCode.OK)]
    [InlineData("/missing.js", HttpStatusCode.NotFound)]
    [InlineData("/api/health", HttpStatusCode.OK)]
    [InlineData("/api/work-orders", HttpStatusCode.Unauthorized)]
    public async Task Every_answer_has_the_security_headers(string address, HttpStatusCode status)
    {
        using var client = api.CreateClient();

        using var response = await client.GetAsync(address, Cancellation);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal(Policy, Header(response, "Content-Security-Policy"));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
        Assert.Equal("no-referrer", Header(response, "Referrer-Policy"));
        Assert.Equal("DENY", Header(response, "X-Frame-Options"));
    }

    // The page to try the API loads its script from another host. It exists in Development only.
    [Fact]
    public async Task Development_has_no_content_security_policy()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync("/api/health", Cancellation);

        Assert.False(response.Headers.Contains("Content-Security-Policy"));
        Assert.Equal("nosniff", Header(response, "X-Content-Type-Options"));
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) ? string.Join(", ", values) : null;
}
