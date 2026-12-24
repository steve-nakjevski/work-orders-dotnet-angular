using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests;

/// <summary>An API that has built Angular files to serve, like the one in the Docker image.</summary>
public sealed class ApiWithWebApp(ApiFixture fixture) : IAsyncLifetime
{
    public const string Page = "<!doctype html><title>Repair Shop</title>";

    private readonly DirectoryInfo _webRoot = Directory.CreateTempSubdirectory("workorders-web-");
    private WebApplicationFactory<Program>? _factory;

    public HttpClient CreateClient() =>
        (_factory ?? throw new InvalidOperationException("The fixture is not started.")).CreateClient();

    public async ValueTask InitializeAsync()
    {
        var cancellation = TestContext.Current.CancellationToken;
        await File.WriteAllTextAsync(Path.Combine(_webRoot.FullName, "index.html"), Page, cancellation);
        await File.WriteAllTextAsync(Path.Combine(_webRoot.FullName, "main-ABCD1234.js"), "console.log(1);", cancellation);
        await File.WriteAllTextAsync(Path.Combine(_webRoot.FullName, "styles-WXYZ5678.css"), "body{}", cancellation);
        await File.WriteAllTextAsync(Path.Combine(_webRoot.FullName, "chunk-C_aP-J2b.js"), "console.log(2);", cancellation);
        await File.WriteAllBytesAsync(Path.Combine(_webRoot.FullName, "favicon.ico"), [0, 0, 1, 0], cancellation);

        // Demo is the environment of the image.
        _factory = fixture.CreateFactory(
            fixture.ConnectionString,
            environment: "Demo",
            ("webroot", _webRoot.FullName), ("SampleData:Enabled", "false"), ("Login:AttemptsPerMinute", "100000"));
        _ = _factory.Server;
    }

    public async ValueTask DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        _webRoot.Delete(recursive: true);
    }
}

public sealed class WebAppTests(ApiWithWebApp api, ApiFixture fixture) : IClassFixture<ApiWithWebApp>
{
    private const string Forever = "public, max-age=31536000, immutable";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/login")]
    [InlineData("/work-orders/0198c5a1-0000-7000-8000-000000000001")]
    [InlineData("/reports/monthly?year=2026&month=3")]
    public async Task A_page_address_opens_the_app_without_a_login_and_is_not_cached(string address)
    {
        using var client = api.CreateClient();

        using var response = await client.GetAsync(address, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(ApiWithWebApp.Page, await response.Content.ReadAsStringAsync(Cancellation));
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
    }

    [Theory]
    [InlineData("/main-ABCD1234.js")]
    [InlineData("/styles-WXYZ5678.css")]
    [InlineData("/chunk-C_aP-J2b.js")]
    public async Task A_file_with_a_hash_in_its_name_is_cached_for_long(string address)
    {
        using var client = api.CreateClient();

        using var response = await client.GetAsync(address, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(Forever, response.Headers.CacheControl?.ToString());
    }

    // The name stays the same when the file changes, so the browser has to ask.
    [Fact]
    public async Task A_file_without_a_hash_is_not_cached()
    {
        using var client = api.CreateClient();

        using var response = await client.GetAsync("/favicon.ico", Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-cache", response.Headers.CacheControl?.ToString());
    }

    // The app page as the answer to a script request would be run as a script.
    [Theory]
    [InlineData("/missing.js")]
    [InlineData("/chunk-ABCD1234.js")]
    [InlineData("/missing.css")]
    [InlineData("/assets/missing.png")]
    public async Task A_missing_file_answers_404_and_not_the_app(string address)
    {
        using var client = api.CreateClient();

        using var response = await client.GetAsync(address, Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.NotEqual("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("Repair Shop", await response.Content.ReadAsStringAsync(Cancellation));
    }

    [Theory]
    [InlineData("/api")]
    [InlineData("/api/no-such-page")]
    [InlineData("/api/no-such-file.js")]
    [InlineData("/API/no-such-page")]
    public async Task An_unknown_api_address_answers_401_as_json_without_a_login(string address)
    {
        using var client = api.CreateClient();

        using var response = await client.GetAsync(address, Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("auth.not_logged_in", await response.ReadCodeAsync());
    }

    [Theory]
    [InlineData("/api/no-such-page")]
    [InlineData("/api/no-such-file.js")]
    public async Task An_unknown_api_address_answers_404_as_json_with_a_login(string address)
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Technician);
        using var client = api.CreateClient();
        await client.LoginAsync(login);

        using var response = await client.GetAsync(address, Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("request.not_found", await response.ReadCodeAsync());
    }

    // A page is only read. A request that changes something has no business outside /api.
    [Fact]
    public async Task A_post_to_a_page_address_does_not_get_the_app()
    {
        using var client = api.CreateClient();

        using var response = await client.PostWithTokenAsync("/work-orders");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task The_api_still_needs_a_login()
    {
        using var client = api.CreateClient();

        using var response = await client.GetAsync("/api/work-orders", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // Local development runs the Angular dev server, so the API has no files and nothing is public.
    [Fact]
    public async Task Without_built_files_a_page_address_stays_behind_the_login()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync("/work-orders", Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
