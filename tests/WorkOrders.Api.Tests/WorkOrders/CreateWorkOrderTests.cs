using System.Net;
using System.Text.RegularExpressions;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.WorkOrders;

public sealed class CreateWorkOrderTests(ApiFixture fixture)
{
    private static Dictionary<string, object?> Body(Guid customerId) => new()
    {
        ["customerId"] = customerId,
        ["title"] = "  Oven does not heat  ",
        ["description"] = "It stays cold on every programme.",
        ["appliance"] = "Oven",
        ["priority"] = "high",
        ["dueDate"] = "2026-04-02",
    };

    [Fact]
    public async Task Returns_401_when_not_logged_in()
    {
        using var client = fixture.CreateClient();

        using var response = await client.SendAsync(HttpMethod.Post, Orders.Url, token: null, Body(Guid.CreateVersion7()));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("auth.not_logged_in", await response.ReadCodeAsync());
    }

    /// <summary>The request has no antiforgery token. The role is checked first, so the answer is 403 and not 400.</summary>
    [Fact]
    public async Task Returns_403_for_a_technician()
    {
        var shop = await Shop.OpenAsync(fixture);
        using var client = await shop.TechnicianClientAsync();

        using var response = await client.SendAsync(HttpMethod.Post, Orders.Url, token: null, Body(shop.Customer.Id));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("auth.forbidden", await response.ReadCodeAsync());
        Assert.Equal(0, await CountOrdersAsync(shop));
    }

    [Fact]
    public async Task Returns_400_for_a_manager_without_the_antiforgery_token()
    {
        var shop = await Shop.OpenAsync(fixture);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.SendAsync(HttpMethod.Post, Orders.Url, token: null, Body(shop.Customer.Id));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("antiforgery.invalid", await response.ReadCodeAsync());
        Assert.Equal(0, await CountOrdersAsync(shop));
    }

    [Fact]
    public async Task A_manager_creates_a_new_order_with_a_number_and_one_history_row()
    {
        var shop = await Shop.OpenAsync(fixture);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(Orders.Url, Body(shop.Customer.Id));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var details = await response.ReadJsonAsync();
        var id = details.GetProperty("id").GetGuid();
        Assert.Equal(Orders.UrlOf(id), response.Headers.Location?.OriginalString);
        Assert.Matches(new Regex("^WO-[0-9]{6}$"), details.GetProperty("number").GetString());
        Assert.Equal("Oven does not heat", details.GetProperty("title").GetString());
        Assert.Equal("high", details.GetProperty("priority").GetString());
        Assert.Equal("2026-04-02", details.GetProperty("dueDate").GetString());
        Assert.Equal("new", details.GetProperty("status").GetString());
        Assert.Equal(1, details.GetProperty("version").GetInt32());
        Assert.Equal("Maria Keller", details.GetProperty("createdByName").GetString());
        Assert.Equal(shop.Customer.Id, details.GetProperty("customer").GetProperty("id").GetGuid());

        var row = Assert.Single(details.GetProperty("history").EnumerateArray());
        Assert.Equal("create", row.GetProperty("action").GetString());
        Assert.Equal("new", row.GetProperty("toStatus").GetString());
        Assert.Equal("Maria Keller", row.GetProperty("changedByName").GetString());

        var saved = await fixture.SavedAsync(id);
        Assert.Equal(shop.Manager.Id, saved.CreatedBy);
        Assert.Equal("Oven does not heat", saved.Title);
        Assert.True(saved.CreatedAt > Shop.Now);
    }

    public static TheoryData<string, object?> BrokenLimits => new()
    {
        { "title", " " },
        { "title", "ab" },
        { "title", new string('a', 121) },
        { "description", new string('a', 2001) },
        { "appliance", null },
        { "appliance", "a" },
        { "priority", null },
        { "priority", 9 },
        { "dueDate", "2101-01-01" },
        { "customerId", null },
    };

    [Theory]
    [MemberData(nameof(BrokenLimits))]
    public async Task A_field_outside_its_limit_returns_400_for_that_field(string field, object? value)
    {
        var shop = await Shop.OpenAsync(fixture);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(Orders.Url, Body(shop.Customer.Id).With(field, value));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ReadErrorsAsync();
        Assert.Equal(field, Assert.Single(errors.EnumerateObject()).Name);
        Assert.Equal(0, await CountOrdersAsync(shop));
    }

    [Fact]
    public async Task The_description_and_the_due_date_can_be_left_out()
    {
        var shop = await Shop.OpenAsync(fixture);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(
            Orders.Url, Body(shop.Customer.Id).Without("description").Without("dueDate"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var saved = await fixture.SavedAsync((await response.ReadJsonAsync()).GetProperty("id").GetGuid());
        Assert.Null(saved.Description);
        Assert.Null(saved.DueDate);
    }

    [Fact]
    public async Task A_customer_id_that_does_not_exist_returns_400_for_that_field()
    {
        var shop = await Shop.OpenAsync(fixture);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(Orders.Url, Body(Guid.CreateVersion7()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ReadErrorsAsync();
        Assert.Equal("customerId", Assert.Single(errors.EnumerateObject()).Name);
    }

    [Fact]
    public async Task An_archived_customer_returns_409_and_gets_no_order()
    {
        var shop = await Shop.OpenAsync(fixture);
        var archived = new Customer("Hotel Seeblick", "030 5550 177", null, null);
        archived.Archive();
        await shop.SaveAsync(archived);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(Orders.Url, Body(archived.Id));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("work_order.customer_archived", await response.ReadCodeAsync());
        var list = await client.GetJsonAsync($"{Orders.Url}?customerId={archived.Id}");
        Assert.Equal(0, list.GetProperty("total").GetInt32());
    }

    private async Task<int> CountOrdersAsync(Shop shop)
    {
        using var manager = await shop.ManagerClientAsync();
        return (await manager.GetJsonAsync(shop.ListUrl)).GetProperty("total").GetInt32();
    }
}
