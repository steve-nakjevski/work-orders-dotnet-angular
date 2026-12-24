using System.Net;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.WorkOrders;

/// <summary>
/// The checks that every endpoint of one order must pass, one row per endpoint.
/// The last test fails when an endpoint is added to the app and not to these rows.
/// </summary>
public sealed class WorkOrderAccessTests(ApiFixture fixture)
{
    private const string Order = "/api/work-orders/{id:guid}";
    private const string Line = Order + "/lines/{lineId:guid}";

    public static TheoryData<string, string> Endpoints => new()
    {
        { "GET", Order },
        { "PUT", Order },
        { "PUT", Order + "/assignee" },
        { "POST", Order + "/status" },
        { "POST", Order + "/notes" },
        { "POST", Order + "/lines" },
        { "PUT", Line },
        { "DELETE", Line },
    };

    public static TheoryData<string, string> ChangingEndpoints => [.. Endpoints.Where(row => row.Data.Item1 != "GET")];

    /// <summary>A note needs no version.</summary>
    public static TheoryData<string, string> EndpointsWithVersion =>
        [.. ChangingEndpoints.Where(row => !row.Data.Item2.EndsWith("/notes", StringComparison.Ordinal))];

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Returns_401_when_not_logged_in(string method, string route)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = await SavedOrderAsync(shop);
        using var client = fixture.CreateClient();

        using var response = await SendAsync(client, method, route, order, withToken: false);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("auth.not_logged_in", await response.ReadCodeAsync());
        await AssertUnchangedAsync(order);
    }

    /// <summary>The same answer as for an order that doesn't exist, so a technician can't find out which ids are in use.</summary>
    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task Another_technicians_order_returns_404(string method, string route)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = await SavedOrderAsync(shop);
        using var client = await fixture.CreateClientAsync(await shop.AnotherTechnicianAsync());

        using var response = await SendAsync(client, method, route, order);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("request.not_found", await response.ReadCodeAsync());
        await AssertUnchangedAsync(order);
    }

    [Theory]
    [MemberData(nameof(Endpoints))]
    public async Task An_order_that_does_not_exist_returns_404(string method, string route)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.Completed);
        using var client = await shop.ManagerClientAsync();

        using var response = await SendAsync(client, method, route, order);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("request.not_found", await response.ReadCodeAsync());
    }

    [Theory]
    [MemberData(nameof(ChangingEndpoints))]
    public async Task A_change_without_the_antiforgery_token_returns_400(string method, string route)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = await SavedOrderAsync(shop);
        using var client = await shop.ManagerClientAsync();

        using var response = await SendAsync(client, method, route, order, withToken: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("antiforgery.invalid", await response.ReadCodeAsync());
        await AssertUnchangedAsync(order);
    }

    [Theory]
    [MemberData(nameof(EndpointsWithVersion))]
    public async Task An_old_version_returns_409(string method, string route)
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = await SavedOrderAsync(shop);
        using var client = await shop.ManagerClientAsync();

        using var response = await SendAsync(client, method, route, order, version: order.Version - 1);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("work_order.stale_version", await response.ReadCodeAsync());
        await AssertUnchangedAsync(order);
    }

    [Fact]
    public void Every_endpoint_of_one_order_is_in_the_rows_above()
    {
        using var scope = fixture.CreateScope();
        var inApp = scope.ServiceProvider.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText!.StartsWith(Order, StringComparison.Ordinal))
            .SelectMany(endpoint => endpoint.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods
                .Select(method => $"{method} {endpoint.RoutePattern.RawText}"))
            .Order();

        var inRows = Endpoints.Select(row => $"{row.Data.Item1} {row.Data.Item2}").Order();

        Assert.Equal(inRows, inApp);
    }

    /// <summary>An order in progress with one part line, so every endpoint has something it could change.</summary>
    private static async Task<WorkOrder> SavedOrderAsync(Shop shop)
    {
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        Shop.Must(order.AddLine(LineKind.Part, "Pump", 1m, 38.50m, shop.Technician.User));
        await shop.SaveAsync(order);
        return order;
    }

    /// <summary>A request that would succeed for a manager with the current version.</summary>
    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client, string method, string route, WorkOrder order, bool withToken = true, int? version = null)
    {
        var sent = version ?? order.Version;
        var url = route
            .Replace("{id:guid}", order.Id.ToString())
            .Replace("{lineId:guid}", order.Lines[0].Id.ToString());
        object? body = (method, route[Order.Length..]) switch
        {
            ("PUT", "") => Orders.EditBody(order, sent).With("title", "Changed"),
            ("PUT", "/assignee") => new { technicianId = (Guid?)null, version = sent },
            ("POST", "/status") => new { action = "waitForParts", comment = "The pump is ordered", version = sent },
            ("POST", "/notes") => new { text = "The pump is broken." },
            ("POST", "/lines") => new { kind = "labour", description = "Replaced the pump", quantity = 1.5, unitPrice = 48, version = sent },
            ("PUT", _) => new { description = "Changed", quantity = 2, unitPrice = 40, version = sent },
            _ => null,
        };

        if (method == "DELETE")
        {
            url += $"?version={sent}";
        }

        var httpMethod = HttpMethod.Parse(method);
        return withToken
            ? client.SendWithTokenAsync(httpMethod, url, body)
            : client.SendAsync(httpMethod, url, token: null, body);
    }

    private async Task AssertUnchangedAsync(WorkOrder order)
    {
        var saved = await fixture.SavedAsync(order.Id);
        Assert.Equal(order.Version, saved.Version);
        Assert.Equal(order.Title, saved.Title);
        Assert.Equal(order.Status, saved.Status);
        Assert.Equal(order.AssignedTechnicianId, saved.AssignedTechnicianId);
        Assert.Equal("Pump", Assert.Single(saved.Lines).Description);
        Assert.Empty(saved.Notes);
        Assert.Equal(order.History.Count, saved.History.Count);
    }
}
