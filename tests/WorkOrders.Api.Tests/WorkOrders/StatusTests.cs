using System.Net;
using System.Text.Json;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.WorkOrders;

/// <summary>
/// The endpoint passes the action to the order and maps the answer. The rules themselves
/// have their own tests in the domain project, so here each name is tried once.
/// </summary>
public sealed class StatusTests(ApiFixture fixture)
{
    [Theory]
    [InlineData(WorkOrderStatus.Assigned, "start", null, "inProgress")]
    [InlineData(WorkOrderStatus.InProgress, "waitForParts", "The pump is ordered", "waitingForParts")]
    [InlineData(WorkOrderStatus.WaitingForParts, "resume", null, "inProgress")]
    [InlineData(WorkOrderStatus.Completed, "reopen", "The machine leaks again", "inProgress")]
    [InlineData(WorkOrderStatus.Completed, "close", null, "closed")]
    [InlineData(WorkOrderStatus.New, "cancel", "The customer bought a new machine", "cancelled")]
    public async Task A_manager_moves_an_order_with_each_action(
        WorkOrderStatus from, string action, string? comment, string expected)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(from);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(
            Orders.StatusUrl(order.Id), new { action, comment, version = order.Version });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var details = await response.ReadJsonAsync();
        Assert.Equal(expected, details.GetProperty("status").GetString());
        Assert.Equal(order.Version + 1, details.GetProperty("version").GetInt32());
        var row = details.GetProperty("history").EnumerateArray().Last();
        Assert.Equal(action, row.GetProperty("action").GetString());
        Assert.Equal(comment, row.GetProperty("comment").GetString());
        Assert.Equal("Maria Keller", row.GetProperty("changedByName").GetString());
        Assert.Equal(order.History.Count + 1, (await fixture.SavedAsync(order.Id)).History.Count);
    }

    /// <summary>
    /// The labour line was saved earlier, by another request. Complete only works
    /// if the order is loaded together with its lines.
    /// </summary>
    [Fact]
    public async Task A_technician_completes_an_own_order_that_already_has_a_labour_line()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        Shop.Must(order.AddLine(LineKind.Labour, "Replaced the pump", 1.5m, 48m, shop.Technician.User));
        await shop.SaveAsync(order);
        using var client = await shop.TechnicianClientAsync();

        using var response = await client.PostWithTokenAsync(
            Orders.StatusUrl(order.Id), new { action = "complete", version = order.Version });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var details = await response.ReadJsonAsync();
        Assert.Equal("completed", details.GetProperty("status").GetString());
        Assert.True(details.GetProperty("completedAt").GetDateTimeOffset() > Shop.Now);
        Assert.Equal(72m, details.GetProperty("labourTotal").GetDecimal());
        Assert.NotNull((await fixture.SavedAsync(order.Id)).CompletedAt);
    }

    [Fact]
    public async Task Complete_without_a_labour_line_returns_409()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        Shop.Must(order.AddLine(LineKind.Part, "Pump", 1m, 38.50m, shop.Technician.User));
        await shop.SaveAsync(order);
        using var client = await shop.TechnicianClientAsync();

        using var response = await client.PostWithTokenAsync(
            Orders.StatusUrl(order.Id), new { action = "complete", version = order.Version });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("work_order.labour_required", await response.ReadCodeAsync());
        Assert.Equal(WorkOrderStatus.InProgress, (await fixture.SavedAsync(order.Id)).Status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task A_missing_comment_returns_409(string? comment)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(
            Orders.StatusUrl(order.Id), new { action = "waitForParts", comment, version = order.Version });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("work_order.comment_required", await response.ReadCodeAsync());
        Assert.Equal(WorkOrderStatus.InProgress, (await fixture.SavedAsync(order.Id)).Status);
    }

    [Fact]
    public async Task The_comment_is_saved_without_the_spaces_around_it()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(
            Orders.StatusUrl(order.Id), new { action = "waitForParts", comment = "  The pump is ordered ", version = order.Version });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await fixture.SavedAsync(order.Id);
        Assert.Equal("The pump is ordered", saved.History.Single(row => row.Action == HistoryAction.WaitForParts).Comment);
    }

    /// <summary>The technician may see this order, so the answer says that the role is the problem.</summary>
    [Fact]
    public async Task A_technician_who_closes_an_own_order_gets_403()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.Completed);
        await shop.SaveAsync(order);
        using var client = await shop.TechnicianClientAsync();

        using var response = await client.PostWithTokenAsync(
            Orders.StatusUrl(order.Id), new { action = "close", version = order.Version });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("work_order.role_not_allowed", await response.ReadCodeAsync());
        Assert.Equal(WorkOrderStatus.Completed, (await fixture.SavedAsync(order.Id)).Status);
    }

    [Fact]
    public async Task An_action_the_status_does_not_allow_returns_409()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order();
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(
            Orders.StatusUrl(order.Id), new { action = "start", version = order.Version });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("work_order.action_not_allowed", await response.ReadCodeAsync());
    }

    /// <summary>A name the API doesn't know can't be read at all, so the answer has no list of fields.</summary>
    [Fact]
    public async Task An_unknown_action_name_returns_400()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.Assigned);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(
            Orders.StatusUrl(order.Id), new { action = "finish", version = order.Version });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("request.invalid", await response.ReadCodeAsync());
        Assert.Equal(WorkOrderStatus.Assigned, (await fixture.SavedAsync(order.Id)).Status);
    }

    public static TheoryData<string, object?> BrokenFields => new()
    {
        { "action", null },
        { "action", 99 },
        { "comment", new string('a', 2001) },
        { "version", null },
    };

    [Theory]
    [MemberData(nameof(BrokenFields))]
    public async Task A_field_outside_its_limit_returns_400_for_that_field(string field, object? value)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();
        var body = new Dictionary<string, object?>
        {
            ["action"] = "waitForParts",
            ["comment"] = "The pump is ordered",
            ["version"] = order.Version,
        };

        using var response = await client.PostWithTokenAsync(Orders.StatusUrl(order.Id), body.With(field, value));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = await response.ReadErrorsAsync();
        Assert.Equal(field, Assert.Single(errors.EnumerateObject()).Name);
        Assert.Equal(WorkOrderStatus.InProgress, (await fixture.SavedAsync(order.Id)).Status);
    }

    [Fact]
    public async Task Reopen_clears_the_completed_date()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.Completed);
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.PostWithTokenAsync(
            Orders.StatusUrl(order.Id), new { action = "reopen", comment = "The machine leaks again", version = order.Version });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await response.ReadJsonAsync()).GetProperty("completedAt").ValueKind);
    }
}
