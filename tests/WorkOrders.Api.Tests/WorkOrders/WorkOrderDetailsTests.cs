using System.Net;
using System.Text.Json;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.WorkOrders;

public sealed class WorkOrderDetailsTests(ApiFixture fixture)
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static string Url(Guid id) => $"/api/work-orders/{id}";

    [Fact]
    public async Task Returns_401_when_not_logged_in()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order();
        await shop.SaveAsync(order);
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync(Url(order.Id), Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("auth.not_logged_in", await response.ReadCodeAsync());
    }

    [Fact]
    public async Task Returns_404_for_an_unknown_id()
    {
        var shop = await Shop.OpenAsync(fixture);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.GetAsync(Url(Guid.CreateVersion7()), Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("request.not_found", await response.ReadCodeAsync());
    }

    /// <summary>Not 403: a technician must not learn that the order exists.</summary>
    [Fact]
    public async Task Returns_404_to_a_technician_for_the_order_of_another_technician()
    {
        var shop = await Shop.OpenAsync(fixture);
        var other = await shop.AnotherTechnicianAsync();
        var theirs = shop.OrderIn(WorkOrderStatus.InProgress, other);
        await shop.SaveAsync(theirs);
        using var client = await shop.TechnicianClientAsync();

        using var response = await client.GetAsync(Url(theirs.Id), Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("request.not_found", await response.ReadCodeAsync());
    }

    [Fact]
    public async Task Returns_404_to_a_technician_for_an_order_nobody_is_assigned_to()
    {
        var shop = await Shop.OpenAsync(fixture);
        var unassigned = shop.Order();
        await shop.SaveAsync(unassigned);
        using var client = await shop.TechnicianClientAsync();

        using var response = await client.GetAsync(Url(unassigned.Id), Cancellation);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task A_manager_gets_the_order_of_any_technician_with_its_data()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order("Dishwasher leaks", Priority.High, new DateOnly(2026, 3, 20));
        Shop.Must(order.Assign(shop.Technician.User, shop.Manager.User, Shop.Now));
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        var details = await client.GetJsonAsync(Url(order.Id));

        Assert.Equal(order.Id, details.GetProperty("id").GetGuid());
        Assert.Equal($"WO-{order.Number:D6}", details.GetProperty("number").GetString());
        Assert.Equal("Dishwasher leaks", details.GetProperty("title").GetString());
        Assert.Equal("It stops after the first cup.", details.GetProperty("description").GetString());
        Assert.Equal("Coffee machine", details.GetProperty("appliance").GetString());
        Assert.Equal("high", details.GetProperty("priority").GetString());
        Assert.Equal("assigned", details.GetProperty("status").GetString());
        Assert.Equal("2026-03-20", details.GetProperty("dueDate").GetString());
        Assert.Equal(Shop.Now, details.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal("Maria Keller", details.GetProperty("createdByName").GetString());
        Assert.Equal(JsonValueKind.Null, details.GetProperty("completedAt").ValueKind);
        Assert.Equal(order.Version, details.GetProperty("version").GetInt32());

        var technician = details.GetProperty("technician");
        Assert.Equal(shop.Technician.Id, technician.GetProperty("id").GetGuid());
        Assert.Equal("Jonas Weber", technician.GetProperty("displayName").GetString());
    }

    [Fact]
    public async Task An_order_without_a_technician_has_none_in_the_answer()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order();
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        var details = await client.GetJsonAsync(Url(order.Id));

        Assert.Equal(JsonValueKind.Null, details.GetProperty("technician").ValueKind);
        Assert.Equal(JsonValueKind.Null, details.GetProperty("dueDate").ValueKind);
        Assert.Empty(details.GetProperty("lines").EnumerateArray());
        Assert.Empty(details.GetProperty("notes").EnumerateArray());
        Assert.Equal(0m, details.GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task A_manager_gets_the_customer_with_all_contact_data()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.Assigned);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        var customer = (await client.GetJsonAsync(Url(order.Id))).GetProperty("customer");

        Assert.Equal(shop.Customer.Id, customer.GetProperty("id").GetGuid());
        Assert.Equal("Cafe Lindenhof", customer.GetProperty("name").GetString());
        Assert.Equal("030 5550 142", customer.GetProperty("phone").GetString());
        Assert.Equal("office@lindenhof.example.com", customer.GetProperty("email").GetString());
        Assert.Equal("Lindenweg 4, Berlin", customer.GetProperty("address").GetString());
        Assert.False(customer.GetProperty("isArchived").GetBoolean());
    }

    /// <summary>The technician calls the customer and drives there. The email address is for the office.</summary>
    [Fact]
    public async Task A_technician_gets_the_customer_of_an_own_order_without_the_email()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.Assigned);
        await shop.SaveAsync(order);
        using var client = await shop.TechnicianClientAsync();

        using var response = await client.GetAsync(Url(order.Id), Cancellation);
        var body = await response.Content.ReadAsStringAsync(Cancellation);
        var customer = JsonDocument.Parse(body).RootElement.GetProperty("customer");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Cafe Lindenhof", customer.GetProperty("name").GetString());
        Assert.Equal("030 5550 142", customer.GetProperty("phone").GetString());
        Assert.Equal("Lindenweg 4, Berlin", customer.GetProperty("address").GetString());
        Assert.Equal(JsonValueKind.Null, customer.GetProperty("email").ValueKind);
        Assert.DoesNotContain("office@lindenhof.example.com", body, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Each line is rounded on its own, half away from zero, and the totals add the rounded lines.</summary>
    [Fact]
    public async Task The_lines_come_with_their_totals_and_the_order_with_the_sums()
    {
        var shop = await Shop.OpenAsync(fixture);
        var technician = shop.Technician.User;
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        Shop.Must(order.AddLine(LineKind.Labour, "Replaced the pump", 1.25m, 49.99m, technician));
        Shop.Must(order.AddLine(LineKind.Part, "Seal ring", 0.15m, 0.30m, technician));
        Shop.Must(order.AddLine(LineKind.Part, "Pump", 3m, 12.40m, technician));
        await shop.SaveAsync(order);
        using var client = await shop.TechnicianClientAsync();

        var details = await client.GetJsonAsync(Url(order.Id));

        var lines = details.GetProperty("lines").EnumerateArray().ToDictionary(
            line => line.GetProperty("description").GetString()!);
        Assert.Equal(3, lines.Count);

        var labour = lines["Replaced the pump"];
        Assert.Equal(order.Lines[0].Id, labour.GetProperty("id").GetGuid());
        Assert.Equal("labour", labour.GetProperty("kind").GetString());
        Assert.Equal(1.25m, labour.GetProperty("quantity").GetDecimal());
        Assert.Equal(49.99m, labour.GetProperty("unitPrice").GetDecimal());
        Assert.Equal(62.49m, labour.GetProperty("total").GetDecimal());

        Assert.Equal("part", lines["Seal ring"].GetProperty("kind").GetString());
        Assert.Equal(0.05m, lines["Seal ring"].GetProperty("total").GetDecimal());
        Assert.Equal(37.20m, lines["Pump"].GetProperty("total").GetDecimal());

        Assert.Equal(62.49m, details.GetProperty("labourTotal").GetDecimal());
        Assert.Equal(37.25m, details.GetProperty("partsTotal").GetDecimal());
        Assert.Equal(99.74m, details.GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task The_notes_come_oldest_first_with_the_name_of_their_author()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        Shop.Must(order.AddNote("The customer is in after 14:00.", shop.Manager.User, Shop.Now.AddMinutes(5)));
        Shop.Must(order.AddNote("The pump is broken.", shop.Technician.User, Shop.Now.AddMinutes(90)));
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        var notes = (await client.GetJsonAsync(Url(order.Id))).GetProperty("notes").EnumerateArray().ToList();

        Assert.Equal(2, notes.Count);
        Assert.Equal("The customer is in after 14:00.", notes[0].GetProperty("text").GetString());
        Assert.Equal("Maria Keller", notes[0].GetProperty("authorName").GetString());
        Assert.Equal(Shop.Now.AddMinutes(5), notes[0].GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal("The pump is broken.", notes[1].GetProperty("text").GetString());
        Assert.Equal("Jonas Weber", notes[1].GetProperty("authorName").GetString());
    }

    [Fact]
    public async Task The_history_comes_oldest_first_with_names_instead_of_ids()
    {
        var shop = await Shop.OpenAsync(fixture);
        var other = await shop.AnotherTechnicianAsync("Lena Brandt");
        var manager = shop.Manager.User;
        var order = shop.Order();
        Shop.Must(order.Assign(shop.Technician.User, manager, Shop.Now.AddMinutes(1)));
        Shop.Must(order.Assign(other.User, manager, Shop.Now.AddMinutes(2)));
        Shop.Must(order.ChangeStatus(StatusAction.Start, null, other.User, Shop.Now.AddMinutes(3)));
        Shop.Must(order.ChangeStatus(StatusAction.WaitForParts, "The pump is ordered", other.User, Shop.Now.AddMinutes(4)));
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        var history = (await client.GetJsonAsync(Url(order.Id))).GetProperty("history").EnumerateArray().ToList();

        Assert.Equal(
            ["create", "assign", "reassign", "start", "waitForParts"],
            history.Select(row => row.GetProperty("action").GetString()));

        var create = history[0];
        Assert.Equal(JsonValueKind.Null, create.GetProperty("fromStatus").ValueKind);
        Assert.Equal("new", create.GetProperty("toStatus").GetString());
        Assert.Equal("Maria Keller", create.GetProperty("changedByName").GetString());
        Assert.Equal(Shop.Now, create.GetProperty("changedAt").GetDateTimeOffset());

        var assign = history[1];
        Assert.Equal("new", assign.GetProperty("fromStatus").GetString());
        Assert.Equal("assigned", assign.GetProperty("toStatus").GetString());
        Assert.Equal(JsonValueKind.Null, assign.GetProperty("fromTechnicianName").ValueKind);
        Assert.Equal("Jonas Weber", assign.GetProperty("toTechnicianName").GetString());

        var reassign = history[2];
        Assert.Equal("Jonas Weber", reassign.GetProperty("fromTechnicianName").GetString());
        Assert.Equal("Lena Brandt", reassign.GetProperty("toTechnicianName").GetString());
        Assert.Equal("Maria Keller", reassign.GetProperty("changedByName").GetString());

        var waiting = history[4];
        Assert.Equal("inProgress", waiting.GetProperty("fromStatus").GetString());
        Assert.Equal("waitingForParts", waiting.GetProperty("toStatus").GetString());
        Assert.Equal("The pump is ordered", waiting.GetProperty("comment").GetString());
        Assert.Equal("Lena Brandt", waiting.GetProperty("changedByName").GetString());
    }

    /// <summary>
    /// The list of actions is the answer of the order itself for the logged-in user.
    /// The test compares with the domain and does not repeat the status rules.
    /// </summary>
    [Theory]
    [InlineData(WorkOrderStatus.New)]
    [InlineData(WorkOrderStatus.Assigned)]
    [InlineData(WorkOrderStatus.InProgress)]
    [InlineData(WorkOrderStatus.WaitingForParts)]
    [InlineData(WorkOrderStatus.Completed)]
    [InlineData(WorkOrderStatus.Closed)]
    [InlineData(WorkOrderStatus.Cancelled)]
    public async Task The_allowed_actions_are_the_ones_the_order_gives_a_manager(WorkOrderStatus status)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(status);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        var details = await client.GetJsonAsync(Url(order.Id));

        Assert.Equal(Expected(order, shop.Manager.User), Actions(details));
    }

    [Theory]
    [InlineData(WorkOrderStatus.Assigned)]
    [InlineData(WorkOrderStatus.InProgress)]
    [InlineData(WorkOrderStatus.WaitingForParts)]
    [InlineData(WorkOrderStatus.Completed)]
    [InlineData(WorkOrderStatus.Closed)]
    public async Task The_allowed_actions_are_the_ones_the_order_gives_its_technician(WorkOrderStatus status)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(status);
        await shop.SaveAsync(order);
        using var client = await shop.TechnicianClientAsync();

        var details = await client.GetJsonAsync(Url(order.Id));

        Assert.Equal(Expected(order, shop.Technician.User), Actions(details));
    }

    [Fact]
    public async Task A_manager_and_the_technician_get_different_actions_for_the_same_order()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        await shop.SaveAsync(order);
        using var manager = await shop.ManagerClientAsync();
        using var technician = await shop.TechnicianClientAsync();

        var forManager = Actions(await manager.GetJsonAsync(Url(order.Id)));
        var forTechnician = Actions(await technician.GetJsonAsync(Url(order.Id)));

        Assert.NotEmpty(forManager);
        Assert.NotEmpty(forTechnician);
        Assert.NotEqual(forManager, forTechnician);
    }

    [Fact]
    public async Task An_open_order_with_a_due_date_before_today_is_overdue()
    {
        var shop = await Shop.OpenAsync(fixture);
        var today = shop.Today();
        var late = shop.Order(dueDate: today.AddDays(-1));
        var onTime = shop.Order(dueDate: today);
        var done = shop.OrderIn(WorkOrderStatus.Completed, dueDate: today.AddDays(-1));
        await shop.SaveAsync(late, onTime, done);
        using var client = await shop.ManagerClientAsync();

        Assert.True((await client.GetJsonAsync(Url(late.Id))).GetProperty("isOverdue").GetBoolean());
        Assert.False((await client.GetJsonAsync(Url(onTime.Id))).GetProperty("isOverdue").GetBoolean());
        Assert.False((await client.GetJsonAsync(Url(done.Id))).GetProperty("isOverdue").GetBoolean());
    }

    [Fact]
    public async Task A_completed_order_has_its_completed_time()
    {
        var shop = await Shop.OpenAsync(fixture);
        var completedAt = Shop.Now.AddHours(3);
        var order = shop.OrderIn(WorkOrderStatus.Completed, completedAt: completedAt);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        var details = await client.GetJsonAsync(Url(order.Id));

        Assert.Equal(completedAt, details.GetProperty("completedAt").GetDateTimeOffset());
        Assert.Equal(order.Version, details.GetProperty("version").GetInt32());
    }

    private static List<(string Action, bool CommentRequired)> Expected(WorkOrder order, User actor) =>
        [.. order.AllowedActions(actor).Select(allowed =>
            (JsonNamingPolicy.CamelCase.ConvertName(allowed.Action.ToString()), allowed.CommentRequired))];

    private static List<(string Action, bool CommentRequired)> Actions(JsonElement details) =>
        [.. details.GetProperty("allowedActions").EnumerateArray().Select(allowed =>
            (allowed.GetProperty("action").GetString()!, allowed.GetProperty("commentRequired").GetBoolean()))];
}
