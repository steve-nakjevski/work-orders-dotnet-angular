using System.Net.Http.Json;
using System.Text.Json;

namespace WorkOrders.Api.Tests.Auth;

/// <summary>What the Angular app does around a login: fetch the antiforgery token and send it back in a header.</summary>
internal static class AuthClient
{
    public const string TokenCookie = "XSRF-TOKEN";
    public const string TokenHeader = "X-XSRF-TOKEN";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public static async Task<string> GetAntiforgeryTokenAsync(this HttpClient client)
    {
        using var response = await client.GetAsync("/api/auth/antiforgery", Cancellation);
        response.EnsureSuccessStatusCode();

        return CookieValue(response, TokenCookie)
            ?? throw new InvalidOperationException("The response has no antiforgery token cookie.");
    }

    public static async Task<HttpResponseMessage> PostWithTokenAsync(this HttpClient client, string url, object? body = null) =>
        await client.PostWithTokenAsync(url, await client.GetAntiforgeryTokenAsync(), body);

    /// <summary>Sends a token the caller already has, as a page does that did not fetch a new one.</summary>
    public static async Task<HttpResponseMessage> PostWithTokenAsync(
        this HttpClient client, string url, string token, object? body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add(TokenHeader, token);
        request.Content = body is null ? null : JsonContent.Create(body);

        return await client.SendAsync(request, Cancellation);
    }

    public static Task<HttpResponseMessage> LoginAsync(this HttpClient client, string? email, string? password) =>
        client.PostWithTokenAsync("/api/auth/login", new { email, password });

    public static async Task LoginAsync(this HttpClient client, TestLogin login)
    {
        using var response = await client.LoginAsync(login.Email, login.Password);
        response.EnsureSuccessStatusCode();
    }

    public static async Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);

    /// <summary>The "code" of a problem details answer.</summary>
    public static async Task<string?> ReadCodeAsync(this HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return (await response.ReadJsonAsync()).GetProperty("code").GetString();
    }

    public static string? CookieValue(HttpResponseMessage response, string name) =>
        SetCookie(response, name)?.Split(';')[0][(name.Length + 1)..];

    /// <summary>The whole Set-Cookie header for one cookie, in lower case, or null.</summary>
    public static string? SetCookie(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.FirstOrDefault(cookie => cookie.StartsWith(name + "=", StringComparison.Ordinal))
            : null;
}
