using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.Auth;

public sealed class LoginTests(ApiFixture fixture)
{
    private const string AuthCookie = "workorders.auth";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(Role.Manager, "manager")]
    [InlineData(Role.Technician, "technician")]
    public async Task Returns_the_user_for_the_right_email_and_password(Role role, string roleInJson)
    {
        var login = await TestLogin.CreateAsync(fixture, role);
        using var client = fixture.CreateClient();

        using var response = await client.LoginAsync(login.Email, login.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal(login.Id, body.GetProperty("id").GetGuid());
        Assert.Equal("Nina Vogel", body.GetProperty("displayName").GetString());
        Assert.Equal(roleInJson, body.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Accepts_the_email_in_any_letter_case()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Manager);
        using var client = fixture.CreateClient();

        using var response = await client.LoginAsync(login.Email.ToUpperInvariant(), login.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Sets_a_cookie_that_scripts_and_other_sites_cannot_use()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Manager);
        using var client = fixture.CreateClient();

        using var response = await client.LoginAsync(login.Email, login.Password);

        var cookie = AuthClient.SetCookie(response, AuthCookie)?.ToLowerInvariant();
        Assert.NotNull(cookie);
        Assert.Contains("; httponly", cookie);
        Assert.Contains("; samesite=strict", cookie);
    }

    [Fact]
    public async Task The_cookie_is_always_secure_outside_development_and_demo()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Manager);
        await using var factory = fixture.CreateFactory(fixture.ConnectionString, environment: "Production");
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        using var response = await client.LoginAsync(login.Email, login.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("; secure", AuthClient.SetCookie(response, AuthCookie)?.ToLowerInvariant());
    }

    [Fact]
    public async Task The_cookie_follows_the_request_in_development()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Manager);
        using var client = fixture.CreateClient();

        using var response = await client.LoginAsync(login.Email, login.Password);

        Assert.DoesNotContain("; secure", AuthClient.SetCookie(response, AuthCookie)?.ToLowerInvariant());
    }

    [Fact]
    public async Task Gives_the_same_answer_for_a_wrong_email_a_wrong_password_and_an_inactive_user()
    {
        var active = await TestLogin.CreateAsync(fixture, Role.Technician);
        var inactive = await TestLogin.CreateAsync(fixture, Role.Technician, isActive: false);
        using var client = fixture.CreateClient();

        using var wrongEmail = await client.LoginAsync("nobody@example.com", active.Password);
        using var wrongPassword = await client.LoginAsync(active.Email, "Wrong-Pass-1");
        using var inactiveUser = await client.LoginAsync(inactive.Email, inactive.Password);

        foreach (var response in new[] { wrongEmail, wrongPassword, inactiveUser })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Null(AuthClient.SetCookie(response, AuthCookie));
        }

        var expected = await ProblemWithoutTraceAsync(wrongEmail);
        Assert.Equal("auth.invalid_credentials", expected.Code);
        Assert.Equal(expected, await ProblemWithoutTraceAsync(wrongPassword));
        Assert.Equal(expected, await ProblemWithoutTraceAsync(inactiveUser));
    }

    [Theory]
    [InlineData(null, "Right-Pass-1", "email")]
    [InlineData("  ", "Right-Pass-1", "email")]
    [InlineData("someone@example.com", null, "password")]
    [InlineData("someone@example.com", "", "password")]
    public async Task Returns_400_with_the_field_when_the_email_or_the_password_is_missing(
        string? email, string? password, string field)
    {
        using var client = fixture.CreateClient();

        using var response = await client.LoginAsync(email, password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("request.invalid", body.GetProperty("code").GetString());
        Assert.True(body.GetProperty("errors").TryGetProperty(field, out _));
    }

    [Fact]
    public async Task Returns_400_with_the_field_for_a_password_too_long_to_be_real()
    {
        using var client = fixture.CreateClient();

        using var response = await client.LoginAsync("someone@example.com", new string('x', 129));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("password", out _));
    }

    [Fact]
    public async Task Returns_400_with_the_field_for_an_email_longer_than_254_characters()
    {
        using var client = fixture.CreateClient();
        var email = new string('a', 255 - "@example.com".Length) + "@example.com";

        using var response = await client.LoginAsync(email, "Right-Pass-1");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.ReadJsonAsync()).GetProperty("errors").TryGetProperty("email", out _));
    }

    [Fact]
    public async Task An_email_of_254_characters_is_not_too_long()
    {
        using var client = fixture.CreateClient();
        var email = new string('a', 254 - "@example.com".Length) + "@example.com";

        using var response = await client.LoginAsync(email, "Right-Pass-1");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Returns_400_for_a_body_that_is_not_json()
    {
        using var client = fixture.CreateClient();
        var token = await client.GetAntiforgeryTokenAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login");
        request.Headers.Add(AuthClient.TokenHeader, token);
        request.Content = new StringContent("{ not json", System.Text.Encoding.UTF8, "application/json");

        using var response = await client.SendAsync(request, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("request.invalid", await response.ReadCodeAsync());
    }

    [Fact]
    public async Task Returns_400_without_the_antiforgery_token_even_for_the_right_password()
    {
        var login = await TestLogin.CreateAsync(fixture, Role.Manager);
        using var client = fixture.CreateClient();

        using var response = await client.PostAsJsonAsync(
            "/api/auth/login", new { email = login.Email, password = login.Password }, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("antiforgery.invalid", await response.ReadCodeAsync());
        Assert.Null(AuthClient.SetCookie(response, AuthCookie));
    }

    [Fact]
    public async Task Hides_the_error_details_when_something_breaks()
    {
        const string nothingListensHere =
            "Host=127.0.0.1;Port=1;Database=workorders;Username=workorders;Password=workorders;Timeout=2";
        await using var factory = fixture.CreateFactory(nothingListensHere, environment: "Production");
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

        using var response = await client.LoginAsync("someone@example.com", "Right-Pass-1");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(Cancellation);
        Assert.Contains("\"code\":\"server.error\"", body);
        Assert.DoesNotContain("Npgsql", body);
        Assert.DoesNotContain("Exception", body);
        Assert.DoesNotContain("127.0.0.1", body);
    }

    private static async Task<(string? Code, string? Title, string? Detail, int Status)> ProblemWithoutTraceAsync(
        HttpResponseMessage response)
    {
        var body = await response.ReadJsonAsync();
        return (
            body.GetProperty("code").GetString(),
            body.GetProperty("title").GetString(),
            body.GetProperty("detail").GetString(),
            body.GetProperty("status").GetInt32());
    }
}
