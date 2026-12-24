using System.Net;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Infrastructure.Seeding;

namespace WorkOrders.Api.Tests;

/// <summary>Demo is the environment of the Compose setup. It gets what Development gets.</summary>
public sealed class DemoEnvironmentTests(ApiFixture fixture)
{
    [Fact]
    public async Task Starting_in_demo_creates_the_tables_adds_the_sample_data_and_sends_the_cookie_over_http()
    {
        var connectionString = await fixture.CreateDatabaseAsync("demo_start");
        await using var factory = fixture.CreateFactory(connectionString, environment: "Demo");
        using var client = factory.CreateClient();

        using var response = await client.LoginAsync("manager@example.com", SampleDataSeeder.DemoPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cookie = AuthClient.SetCookie(response, "workorders.auth")?.ToLowerInvariant();
        Assert.NotNull(cookie);
        Assert.DoesNotContain("; secure", cookie);
    }
}
