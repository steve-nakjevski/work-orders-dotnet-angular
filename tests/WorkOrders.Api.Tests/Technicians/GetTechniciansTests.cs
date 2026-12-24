using System.Net;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.Technicians;

public sealed class GetTechniciansTests(ApiFixture fixture)
{
    private const string Url = "/api/technicians";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Returns_401_when_not_logged_in()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync(Url, Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("auth.not_logged_in", await response.ReadCodeAsync());
    }

    [Fact]
    public async Task Returns_403_for_a_technician()
    {
        var technician = await TestLogin.CreateAsync(fixture, Role.Technician);
        using var client = await fixture.CreateClientAsync(technician);

        using var response = await client.GetAsync(Url, Cancellation);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("auth.forbidden", await response.ReadCodeAsync());
    }

    [Fact]
    public async Task Returns_the_active_technicians_and_nobody_else()
    {
        var manager = await TestLogin.CreateAsync(fixture, Role.Manager);
        var active = await TestLogin.CreateAsync(fixture, Role.Technician);
        var inactive = await TestLogin.CreateAsync(fixture, Role.Technician, isActive: false);
        using var client = await fixture.CreateClientAsync(manager);

        var technicians = await client.GetJsonAsync(Url);

        var ids = technicians.EnumerateArray().Select(technician => technician.GetProperty("id").GetGuid()).ToList();
        Assert.Contains(active.Id, ids);
        Assert.DoesNotContain(inactive.Id, ids);
        Assert.DoesNotContain(manager.Id, ids);
    }

    [Fact]
    public async Task Returns_the_id_and_the_name_sorted_by_name()
    {
        // Other tests add technicians too, so this one looks only at its own two.
        var manager = await TestLogin.CreateAsync(fixture, Role.Manager);
        var later = await TestLogin.CreateAsync(fixture, Role.Technician, displayName: "Zeno Brandt");
        var earlier = await TestLogin.CreateAsync(fixture, Role.Technician, displayName: "Ada Brandt");
        using var client = await fixture.CreateClientAsync(manager);

        var technicians = await client.GetJsonAsync(Url);

        var mine = technicians.EnumerateArray()
            .Where(technician => technician.GetProperty("id").GetGuid() is var id && (id == later.Id || id == earlier.Id))
            .Select(technician => technician.GetProperty("displayName").GetString());
        Assert.Equal(["Ada Brandt", "Zeno Brandt"], mine);
    }
}
