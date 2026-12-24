using System.Net;
using System.Text.Json;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.WorkOrders;

public sealed class AssigneeTests(ApiFixture fixture)
{
    [Fact]
    public async Task A_manager_assigns_a_new_order()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order();
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.AssigneeUrl(order.Id), new { technicianId = shop.Technician.Id, version = order.Version });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var details = await response.ReadJsonAsync();
        Assert.Equal("assigned", details.GetProperty("status").GetString());
        Assert.Equal("Jonas Weber", details.GetProperty("technician").GetProperty("displayName").GetString());
        Assert.Equal(order.Version + 1, details.GetProperty("version").GetInt32());
        var row = details.GetProperty("history").EnumerateArray().Last();
        Assert.Equal("assign", row.GetProperty("action").GetString());
        Assert.Equal("Jonas Weber", row.GetProperty("toTechnicianName").GetString());
        Assert.Equal(shop.Technician.Id, (await fixture.SavedAsync(order.Id)).AssignedTechnicianId);
    }

    [Fact]
    public async Task A_manager_reassigns_an_order_and_the_status_stays()
    {
        var shop = await Shop.OpenAsync(fixture);
        var other = await shop.AnotherTechnicianAsync();
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.AssigneeUrl(order.Id), new { technicianId = other.Id, version = order.Version });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var details = await response.ReadJsonAsync();
        Assert.Equal("inProgress", details.GetProperty("status").GetString());
        Assert.Equal("Lena Brandt", details.GetProperty("technician").GetProperty("displayName").GetString());
        var row = details.GetProperty("history").EnumerateArray().Last();
        Assert.Equal("reassign", row.GetProperty("action").GetString());
        Assert.Equal("Jonas Weber", row.GetProperty("fromTechnicianName").GetString());
        Assert.Equal("Lena Brandt", row.GetProperty("toTechnicianName").GetString());
    }

    [Fact]
    public async Task Null_takes_the_technician_off_an_assigned_order()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.Assigned);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.AssigneeUrl(order.Id), new { technicianId = (Guid?)null, version = order.Version });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var details = await response.ReadJsonAsync();
        Assert.Equal("new", details.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, details.GetProperty("technician").ValueKind);
        Assert.Equal("unassign", details.GetProperty("history").EnumerateArray().Last().GetProperty("action").GetString());
        Assert.Null((await fixture.SavedAsync(order.Id)).AssignedTechnicianId);
    }

    /// <summary>
    /// Only a null that was written takes the technician off. A field that is left out or
    /// misspelled looks the same after reading, so the request must be refused before that.
    /// </summary>
    [Theory]
    [InlineData("{ \"version\": 0 }")]
    [InlineData("{ \"technicanId\": null, \"version\": 0 }")]
    public async Task A_request_without_the_technician_field_returns_400_and_unassigns_nobody(string json)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.Assigned);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();
        var body = JsonSerializer.Deserialize<Dictionary<string, object?>>(json)!.With("version", order.Version);

        using var response = await client.PutWithTokenAsync(Orders.AssigneeUrl(order.Id), body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("request.invalid", await response.ReadCodeAsync());
        var saved = await fixture.SavedAsync(order.Id);
        Assert.Equal(shop.Technician.Id, saved.AssignedTechnicianId);
        Assert.Equal(order.Version, saved.Version);
    }

    [Fact]
    public async Task The_same_technician_again_keeps_the_version_and_the_history()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.Assigned);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.AssigneeUrl(order.Id), new { technicianId = shop.Technician.Id, version = order.Version });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await fixture.SavedAsync(order.Id);
        Assert.Equal(order.Version, saved.Version);
        Assert.Equal(order.History.Count, saved.History.Count);
    }

    [Fact]
    public async Task A_technician_id_that_does_not_exist_returns_400_for_that_field()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order();
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.AssigneeUrl(order.Id), new { technicianId = Guid.CreateVersion7(), version = order.Version });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ReadErrorsAsync();
        Assert.Equal("technicianId", Assert.Single(errors.EnumerateObject()).Name);
    }

    [Fact]
    public async Task A_missing_version_returns_400_for_that_field()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order();
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.AssigneeUrl(order.Id), new { technicianId = shop.Technician.Id });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ReadErrorsAsync();
        Assert.Equal("version", Assert.Single(errors.EnumerateObject()).Name);
        Assert.Null((await fixture.SavedAsync(order.Id)).AssignedTechnicianId);
    }

    [Fact]
    public async Task An_inactive_technician_returns_409()
    {
        var shop = await Shop.OpenAsync(fixture);
        var inactive = await TestLogin.CreateAsync(fixture, Role.Technician, isActive: false);
        var order = shop.Order();
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.AssigneeUrl(order.Id), new { technicianId = inactive.Id, version = order.Version });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("work_order.technician_not_available", await response.ReadCodeAsync());
        Assert.Null((await fixture.SavedAsync(order.Id)).AssignedTechnicianId);
    }

    [Fact]
    public async Task A_manager_as_the_technician_returns_409()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order();
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.AssigneeUrl(order.Id), new { technicianId = shop.Manager.Id, version = order.Version });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("work_order.technician_not_available", await response.ReadCodeAsync());
    }

    [Fact]
    public async Task Taking_the_technician_off_a_new_order_returns_409()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order();
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.AssigneeUrl(order.Id), new { technicianId = (Guid?)null, version = order.Version });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("work_order.action_not_allowed", await response.ReadCodeAsync());
    }

    [Fact]
    public async Task A_technician_gets_403_on_an_own_order()
    {
        var shop = await Shop.OpenAsync(fixture);
        var other = await shop.AnotherTechnicianAsync();
        var order = shop.OrderIn(WorkOrderStatus.Assigned);
        await shop.SaveAsync(order);
        using var client = await shop.TechnicianClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.AssigneeUrl(order.Id), new { technicianId = other.Id, version = order.Version });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("work_order.role_not_allowed", await response.ReadCodeAsync());
        Assert.Equal(shop.Technician.Id, (await fixture.SavedAsync(order.Id)).AssignedTechnicianId);
    }
}
