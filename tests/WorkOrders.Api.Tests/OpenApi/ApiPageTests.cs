using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace WorkOrders.Api.Tests.OpenApi;

/// <summary>The API description and its page are a tool for development. Nothing else serves them.</summary>
public sealed class ApiPageTests(ApiFixture fixture)
{
    private const string DocumentUrl = "/openapi/v1.json";
    private const string PageUrl = "/scalar";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Development_serves_the_description_without_a_login()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync(DocumentUrl, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Cancellation)).RootElement;
        var paths = document.GetProperty("paths").EnumerateObject().Select(path => path.Name).ToList();
        Assert.Contains("/api/auth/login", paths);
        Assert.Contains("/api/technicians", paths);
        Assert.Contains("/api/customers/{id}", paths);
        Assert.Contains("/api/work-orders", paths);
        Assert.Contains("/api/work-orders/{id}", paths);
    }

    [Fact]
    public async Task Development_serves_the_page_without_a_login()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync(PageUrl, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
    }

    /// <summary>
    /// The test reads the routes of the app. A request would not tell enough: without a login
    /// every unknown address answers 401, the same as a page that exists and needs a login.
    /// </summary>
    [Theory]
    [InlineData("Development", true)]
    [InlineData("Demo", false)]
    [InlineData("Production", false)]
    public async Task Only_development_has_routes_for_them(string environment, bool expected)
    {
        await using var factory = fixture.CreateFactory(
            fixture.ConnectionString, environment, ("SampleData:Enabled", "false"));

        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Select(endpoint => endpoint.RoutePattern.RawText ?? "")
            .ToList();

        Assert.Contains(routes, route => route.StartsWith("/api/", StringComparison.Ordinal));
        Assert.Equal(expected, routes.Any(route => route.StartsWith("/openapi", StringComparison.Ordinal)));
        Assert.Equal(expected, routes.Any(route => route.StartsWith("/scalar", StringComparison.Ordinal)));
    }
}
