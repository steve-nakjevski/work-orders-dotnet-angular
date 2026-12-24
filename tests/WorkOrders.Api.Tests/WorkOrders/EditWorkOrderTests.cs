using System.Net;
using System.Text.Json;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.WorkOrders;

public sealed class EditWorkOrderTests(ApiFixture fixture)
{
    [Fact]
    public async Task A_manager_edits_the_details_and_gets_the_order_with_the_next_version()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(Orders.UrlOf(order.Id), new
        {
            customerId = shop.Customer.Id,
            title = "  Dishwasher leaks  ",
            description = "   ",
            appliance = " Dishwasher ",
            priority = "urgent",
            dueDate = "2026-04-02",
            version = order.Version,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var details = await response.ReadJsonAsync();
        Assert.Equal("Dishwasher leaks", details.GetProperty("title").GetString());
        Assert.Equal(JsonValueKind.Null, details.GetProperty("description").ValueKind);
        Assert.Equal("Dishwasher", details.GetProperty("appliance").GetString());
        Assert.Equal("urgent", details.GetProperty("priority").GetString());
        Assert.Equal("2026-04-02", details.GetProperty("dueDate").GetString());
        Assert.Equal(order.Version + 1, details.GetProperty("version").GetInt32());
        Assert.Equal("inProgress", details.GetProperty("status").GetString());
        Assert.NotEmpty(details.GetProperty("allowedActions").EnumerateArray());

        var saved = await fixture.SavedAsync(order.Id);
        Assert.Equal("Dishwasher leaks", saved.Title);
        Assert.Null(saved.Description);
        Assert.Equal(Priority.Urgent, saved.Priority);
        Assert.Equal(new DateOnly(2026, 4, 2), saved.DueDate);
        Assert.Equal(order.History.Count, saved.History.Count);
    }

    [Fact]
    public async Task The_same_values_again_keep_the_version()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order(dueDate: new DateOnly(2026, 3, 20));
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.UrlOf(order.Id), Orders.EditBody(order).With("title", $"  {order.Title}  "));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(order.Version, (await response.ReadJsonAsync()).GetProperty("version").GetInt32());
        Assert.Equal(order.Version, (await fixture.SavedAsync(order.Id)).Version);
    }

    public static TheoryData<string, object?> BrokenLimits => new()
    {
        { "title", null },
        { "title", "ab" },
        { "title", new string('a', 121) },
        { "description", new string('a', 2001) },
        { "appliance", " " },
        { "appliance", "a" },
        { "appliance", new string('a', 121) },
        { "priority", null },
        { "priority", 9 },
        { "dueDate", "1999-12-31" },
        { "customerId", null },
        { "version", null },
    };

    [Theory]
    [MemberData(nameof(BrokenLimits))]
    public async Task A_field_outside_its_limit_returns_400_for_that_field(string field, object? value)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order();
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.UrlOf(order.Id), Orders.EditBody(order).With("title", "A new title").With(field, value));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ReadErrorsAsync();
        Assert.Equal(field, Assert.Single(errors.EnumerateObject()).Name);
        Assert.Equal(order.Title, (await fixture.SavedAsync(order.Id)).Title);
    }

    [Fact]
    public async Task A_customer_id_that_does_not_exist_returns_400_for_that_field()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order();
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.UrlOf(order.Id),
            Orders.EditBody(order).With("title", "A new title").With("customerId", Guid.CreateVersion7()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ReadErrorsAsync();
        Assert.Equal("customerId", Assert.Single(errors.EnumerateObject()).Name);
        Assert.Equal(order.Title, (await fixture.SavedAsync(order.Id)).Title);
    }

    [Fact]
    public async Task The_customer_of_a_new_order_can_be_changed()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order();
        var other = new Customer("Hotel Seeblick", "030 5550 177", null, null);
        await shop.SaveAsync(order, other);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.UrlOf(order.Id), Orders.EditBody(order).With("customerId", other.Id));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var details = await response.ReadJsonAsync();
        Assert.Equal("Hotel Seeblick", details.GetProperty("customer").GetProperty("name").GetString());
        Assert.Equal(order.Version + 1, details.GetProperty("version").GetInt32());
    }

    /// <summary>
    /// The customer is checked before the details. If the title were saved first,
    /// the request would be refused and still leave a new title behind.
    /// </summary>
    [Fact]
    public async Task Another_customer_on_an_order_that_is_not_new_returns_409_and_the_new_title_is_not_saved()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.Assigned);
        var other = new Customer("Hotel Seeblick", "030 5550 177", null, null);
        await shop.SaveAsync(order, other);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.UrlOf(order.Id),
            Orders.EditBody(order).With("customerId", other.Id).With("title", "A new title"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("work_order.customer_locked", await response.ReadCodeAsync());
        var saved = await fixture.SavedAsync(order.Id);
        Assert.Equal(order.Title, saved.Title);
        Assert.Equal(order.Version, saved.Version);
        Assert.Equal(shop.Customer.Id, saved.CustomerId);
    }

    [Fact]
    public async Task An_archived_customer_returns_409_and_the_new_title_is_not_saved()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order();
        var archived = new Customer("Hotel Seeblick", "030 5550 177", null, null);
        archived.Archive();
        await shop.SaveAsync(order, archived);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.UrlOf(order.Id),
            Orders.EditBody(order).With("customerId", archived.Id).With("title", "A new title"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("work_order.customer_archived", await response.ReadCodeAsync());
        var saved = await fixture.SavedAsync(order.Id);
        Assert.Equal(order.Title, saved.Title);
        Assert.Equal(order.Version, saved.Version);
    }

    [Theory]
    [InlineData(WorkOrderStatus.Closed)]
    [InlineData(WorkOrderStatus.Cancelled)]
    public async Task A_final_order_returns_409(WorkOrderStatus status)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(status);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.UrlOf(order.Id), Orders.EditBody(order).With("title", "A new title"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("work_order.action_not_allowed", await response.ReadCodeAsync());
        Assert.Equal(order.Title, (await fixture.SavedAsync(order.Id)).Title);
    }

    /// <summary>The technician may see this order, so the answer says that the role is the problem.</summary>
    [Fact]
    public async Task A_technician_gets_403_on_an_own_order()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        await shop.SaveAsync(order);
        using var client = await shop.TechnicianClientAsync();

        using var response = await client.PutWithTokenAsync(
            Orders.UrlOf(order.Id), Orders.EditBody(order).With("title", "A new title"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("work_order.role_not_allowed", await response.ReadCodeAsync());
        Assert.Equal(order.Title, (await fixture.SavedAsync(order.Id)).Title);
    }

    [Fact]
    public async Task An_unknown_order_returns_404()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order();
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PutWithTokenAsync(Orders.UrlOf(order.Id), Orders.EditBody(order));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("request.not_found", await response.ReadCodeAsync());
    }
}
