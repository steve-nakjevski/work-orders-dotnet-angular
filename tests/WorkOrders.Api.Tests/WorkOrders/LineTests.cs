using System.Net;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.WorkOrders;

public sealed class LineTests(ApiFixture fixture)
{
    private static Dictionary<string, object?> Body(int version) => new()
    {
        ["kind"] = "part",
        ["description"] = "  Door seal  ",
        ["quantity"] = 2,
        ["unitPrice"] = 19.99m,
        ["version"] = version,
    };

    [Fact]
    public async Task A_technician_adds_a_line_to_an_own_order()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        await shop.SaveAsync(order);
        using var client = await shop.TechnicianClientAsync();

        using var response = await client.PostWithTokenAsync(Orders.LinesUrl(order.Id), Body(order.Version));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var details = await response.ReadJsonAsync();
        var line = Assert.Single(details.GetProperty("lines").EnumerateArray());
        Assert.Equal("part", line.GetProperty("kind").GetString());
        Assert.Equal("Door seal", line.GetProperty("description").GetString());
        Assert.Equal(39.98m, line.GetProperty("total").GetDecimal());
        Assert.Equal(39.98m, details.GetProperty("partsTotal").GetDecimal());
        Assert.Equal(order.Version + 1, details.GetProperty("version").GetInt32());

        var saved = Assert.Single((await fixture.SavedAsync(order.Id)).Lines);
        Assert.Equal(2m, saved.Quantity);
        Assert.Equal(19.99m, saved.UnitPrice);
    }

    [Fact]
    public async Task A_manager_edits_a_line()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.Completed);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.LineUrl(order.Id, order.Lines[0].Id),
            new { description = "Replaced the pump and the hose", quantity = 2.25, unitPrice = 48, version = order.Version });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var details = await response.ReadJsonAsync();
        var line = Assert.Single(details.GetProperty("lines").EnumerateArray());
        Assert.Equal("labour", line.GetProperty("kind").GetString());
        Assert.Equal("Replaced the pump and the hose", line.GetProperty("description").GetString());
        Assert.Equal(108m, details.GetProperty("labourTotal").GetDecimal());
        Assert.Equal(order.Version + 1, details.GetProperty("version").GetInt32());
        Assert.Equal(2.25m, Assert.Single((await fixture.SavedAsync(order.Id)).Lines).Quantity);
    }

    [Fact]
    public async Task A_line_is_deleted_with_the_version_in_the_address()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        Shop.Must(order.AddLine(LineKind.Part, "Pump", 1m, 38.50m, shop.Technician.User));
        await shop.SaveAsync(order);
        using var client = await shop.TechnicianClientAsync();

        using var response = await client.SendWithTokenAsync(
            HttpMethod.Delete, Orders.LineUrl(order.Id, order.Lines[0].Id, order.Version));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var details = await response.ReadJsonAsync();
        Assert.Empty(details.GetProperty("lines").EnumerateArray());
        Assert.Equal(order.Version + 1, details.GetProperty("version").GetInt32());
        Assert.Empty((await fixture.SavedAsync(order.Id)).Lines);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?version=abc")]
    public async Task A_delete_without_a_version_returns_400(string query)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        Shop.Must(order.AddLine(LineKind.Part, "Pump", 1m, 38.50m, shop.Technician.User));
        await shop.SaveAsync(order);
        using var client = await shop.TechnicianClientAsync();

        using var response = await client.SendWithTokenAsync(
            HttpMethod.Delete, Orders.LineUrl(order.Id, order.Lines[0].Id) + query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("request.invalid", await response.ReadCodeAsync());
        Assert.Single((await fixture.SavedAsync(order.Id)).Lines);
    }

    public static TheoryData<string, object?> BrokenLimits => new()
    {
        { "kind", null },
        { "kind", 7 },
        { "description", null },
        { "description", "a" },
        { "description", new string('a', 201) },
        { "quantity", null },
        { "quantity", 0 },
        { "quantity", -1 },
        { "quantity", 1000.01m },
        { "quantity", 1.255m },
        { "unitPrice", null },
        { "unitPrice", -0.01m },
        { "unitPrice", 100000.01m },
        { "unitPrice", 9.999m },
        { "version", null },
    };

    [Theory]
    [MemberData(nameof(BrokenLimits))]
    public async Task A_new_line_outside_a_limit_returns_400_for_that_field(string field, object? value)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        await shop.SaveAsync(order);
        using var client = await shop.TechnicianClientAsync();

        using var response = await client.PostWithTokenAsync(
            Orders.LinesUrl(order.Id), Body(order.Version).With(field, value));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ReadErrorsAsync();
        Assert.Equal(field, Assert.Single(errors.EnumerateObject()).Name);
        Assert.Empty((await fixture.SavedAsync(order.Id)).Lines);
    }

    [Theory]
    [InlineData("description", "a")]
    [InlineData("quantity", 0)]
    [InlineData("quantity", 1.255)]
    [InlineData("unitPrice", 100000.01)]
    [InlineData("version", null)]
    public async Task An_edited_line_outside_a_limit_returns_400_for_that_field(string field, object? value)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.Completed);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.LineUrl(order.Id, order.Lines[0].Id), Body(order.Version).Without("kind").With(field, value));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ReadErrorsAsync();
        Assert.Equal(field, Assert.Single(errors.EnumerateObject()).Name);
        Assert.Equal("Replaced the pump", Assert.Single((await fixture.SavedAsync(order.Id)).Lines).Description);
    }

    [Fact]
    public async Task The_highest_numbers_and_a_free_part_are_accepted()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        await shop.SaveAsync(order);
        using var client = await shop.TechnicianClientAsync();

        using var highest = await client.PostWithTokenAsync(
            Orders.LinesUrl(order.Id), Body(order.Version).With("quantity", 1000).With("unitPrice", 100000));
        using var free = await client.PostWithTokenAsync(
            Orders.LinesUrl(order.Id), Body(order.Version + 1).With("quantity", 0.01m).With("unitPrice", 0));

        Assert.Equal(HttpStatusCode.OK, highest.StatusCode);
        Assert.Equal(HttpStatusCode.OK, free.StatusCode);
        Assert.Equal(100_000_000m, (await free.ReadJsonAsync()).GetProperty("total").GetDecimal());
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task A_line_that_is_not_on_the_order_returns_404(string method)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        var other = shop.OrderIn(WorkOrderStatus.Completed);
        await shop.SaveAsync(order, other);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.SendWithTokenAsync(
            HttpMethod.Parse(method),
            Orders.LineUrl(order.Id, other.Lines[0].Id, order.Version),
            method == "PUT" ? Body(order.Version).Without("kind") : null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("work_order.line_not_found", await response.ReadCodeAsync());
        Assert.Single((await fixture.SavedAsync(other.Id)).Lines);
    }

    /// <summary>
    /// The lines were saved earlier, by another request. The order can only refuse
    /// if it is loaded together with them.
    /// </summary>
    [Fact]
    public async Task The_last_labour_line_of_a_completed_order_stays()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.Completed);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.SendWithTokenAsync(
            HttpMethod.Delete, Orders.LineUrl(order.Id, order.Lines[0].Id, order.Version));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("work_order.labour_required", await response.ReadCodeAsync());
        Assert.Single((await fixture.SavedAsync(order.Id)).Lines);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("DELETE")]
    public async Task A_technician_gets_409_on_a_completed_order(string method)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.Completed);
        await shop.SaveAsync(order);
        using var client = await shop.TechnicianClientAsync();
        var lineId = order.Lines[0].Id;

        using var response = method switch
        {
            "POST" => await client.PostWithTokenAsync(Orders.LinesUrl(order.Id), Body(order.Version)),
            "PUT" => await client.PutWithTokenAsync(Orders.LineUrl(order.Id, lineId), Body(order.Version).Without("kind")),
            _ => await client.SendWithTokenAsync(HttpMethod.Delete, Orders.LineUrl(order.Id, lineId, order.Version)),
        };

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("work_order.action_not_allowed", await response.ReadCodeAsync());
        var saved = await fixture.SavedAsync(order.Id);
        Assert.Equal("Replaced the pump", Assert.Single(saved.Lines).Description);
        Assert.Equal(order.Version, saved.Version);
    }

    [Theory]
    [InlineData(WorkOrderStatus.Closed)]
    [InlineData(WorkOrderStatus.Cancelled)]
    public async Task A_final_order_takes_no_new_line(WorkOrderStatus status)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(status);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(Orders.LinesUrl(order.Id), Body(order.Version));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("work_order.action_not_allowed", await response.ReadCodeAsync());
    }
}
