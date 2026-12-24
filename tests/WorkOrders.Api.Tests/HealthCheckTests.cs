using System.Net;

namespace WorkOrders.Api.Tests;

public sealed class HealthCheckTests(ApiFixture fixture)
{
    [Fact]
    public async Task Returns_200_when_the_database_answers()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync("/api/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Returns_503_without_error_details_when_the_database_is_down()
    {
        const string nothingListensHere =
            "Host=127.0.0.1;Port=1;Database=workorders;Username=workorders;Password=workorders;Timeout=2";

        // Development applies migrations at startup, so an API without a database only starts in Production.
        await using var factory = fixture.CreateFactory(nothingListensHere, environment: "Production");
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/health", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Unhealthy", body);
    }
}
