using System.Net;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.Customers;

/// <summary>Who may use the customer endpoints, and in which order the checks run.</summary>
public sealed class CustomerAccessTests(ApiFixture fixture)
{
    private static readonly object ValidBody = new { name = "Cafe Lindenhof", phone = "030 5550 142" };

    public static TheoryData<string, string> Endpoints => new()
    {
        { "GET", "/api/customers" },
        { "POST", "/api/customers" },
        { "GET", "/api/customers/{id}" },
        { "PUT", "/api/customers/{id}" },
        { "POST", "/api/customers/{id}/archive" },
    };

    public static TheoryData<string, string> ChangingEndpoints => new()
    {
        { "POST", "/api/customers" },
        { "PUT", "/api/customers/{id}" },
        { "POST", "/api/customers/{id}/archive" },
    };

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Returns_401_when_not_logged_in(string method, string url)
    {
        using var client = fixture.CreateClient();

        using var response = await SendWithoutTokenAsync(client, method, url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("auth.not_logged_in", await response.ReadCodeAsync());
    }

    /// <summary>The request has no antiforgery token. The role is checked first, so the answer is 403 and not 400.</summary>
    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Returns_403_for_a_technician(string method, string url)
    {
        var technician = await TestLogin.CreateAsync(fixture, Role.Technician);
        using var client = await fixture.CreateClientAsync(technician);

        using var response = await SendWithoutTokenAsync(client, method, url);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("auth.forbidden", await response.ReadCodeAsync());
    }

    [Theory]
    [MemberData(nameof(ChangingEndpoints))]
    public async Task Returns_400_for_a_manager_without_the_antiforgery_token(string method, string url)
    {
        var manager = await TestLogin.CreateAsync(fixture, Role.Manager);
        using var client = await fixture.CreateClientAsync(manager);

        using var response = await SendWithoutTokenAsync(client, method, url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("antiforgery.invalid", await response.ReadCodeAsync());
    }

    [Fact]
    public async Task A_put_without_the_token_changes_nothing()
    {
        var manager = await TestLogin.CreateAsync(fixture, Role.Manager);
        var customer = new Customer("Cafe Lindenhof", "030 5550 142", null, null);
        await fixture.SaveAsync(customer);
        using var client = await fixture.CreateClientAsync(manager);

        using var response = await client.SendAsync(
            HttpMethod.Put, $"/api/customers/{customer.Id}", token: null, new { name = "Changed", phone = "030 5550 999" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var saved = await client.GetJsonAsync($"/api/customers/{customer.Id}");
        Assert.Equal("Cafe Lindenhof", saved.GetProperty("name").GetString());
    }

    private static Task<HttpResponseMessage> SendWithoutTokenAsync(HttpClient client, string method, string url)
    {
        var httpMethod = HttpMethod.Parse(method);
        var body = httpMethod == HttpMethod.Get || url.EndsWith("/archive", StringComparison.Ordinal) ? null : ValidBody;
        return client.SendAsync(httpMethod, url.Replace("{id}", Guid.CreateVersion7().ToString()), token: null, body);
    }
}
