using System.Net;
using System.Text.Json;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Api.Tests.Time;
using WorkOrders.Api.Tests.WorkOrders;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.Dashboard;

/// <summary>
/// One API with a known set of orders. The clock stands at 00:30 on 1 April at the company,
/// which is still 31 March in UTC, so a number that used the UTC day or month would be wrong here.
/// </summary>
public sealed class DashboardApi(ApiFixture fixture) : IAsyncLifetime
{
    public static readonly DateTimeOffset Now = new(2026, 3, 31, 22, 30, 0, TimeSpan.Zero);

    private ApiAtFixedTime? _api;

    internal ApiAtFixedTime Api => _api ?? throw new InvalidOperationException("The fixture is not started.");

    internal TestLogin Manager { get; private set; } = null!;

    internal TestLogin Technician { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        _api = await ApiAtFixedTime.StartAsync(fixture, "dashboard", Now);
        Manager = await _api.CreateLoginAsync(Role.Manager, "Maria Keller");
        Technician = await _api.CreateLoginAsync(Role.Technician, "Jonas Weber");
        var other = await _api.CreateLoginAsync(Role.Technician, "Lena Brandt");
        var customer = new Customer("Cafe Lindenhof", "030 5550 142", "office@lindenhof.example.com", "Lindenweg 4, Berlin");
        await _api.SaveAsync(customer);

        // Only used to build orders. They are saved through the API of this fixture, not the shared one.
        var shop = new Shop(fixture, Manager, Technician, customer);
        var lastDayOfMarch = new DateOnly(2026, 3, 31);
        var firstDayOfApril = new DateOnly(2026, 4, 1);
        var justInApril = new DateTimeOffset(2026, 3, 31, 22, 10, 0, TimeSpan.Zero);
        var stillInMarch = new DateTimeOffset(2026, 3, 31, 21, 50, 0, TimeSpan.Zero);

        await _api.SaveAsync(
            shop.OrderIn(WorkOrderStatus.New),
            shop.OrderIn(WorkOrderStatus.New, dueDate: lastDayOfMarch),

            shop.OrderIn(WorkOrderStatus.Assigned),
            shop.OrderIn(WorkOrderStatus.Assigned, dueDate: lastDayOfMarch),
            shop.OrderIn(WorkOrderStatus.Assigned, other),

            shop.OrderIn(WorkOrderStatus.InProgress, dueDate: firstDayOfApril),
            shop.OrderIn(WorkOrderStatus.InProgress, other, dueDate: lastDayOfMarch),
            shop.OrderIn(WorkOrderStatus.InProgress, other),

            shop.OrderIn(WorkOrderStatus.WaitingForParts, dueDate: new DateOnly(2026, 3, 20)),
            shop.OrderIn(WorkOrderStatus.WaitingForParts, other),

            // A finished order is never overdue, whatever its due date says.
            shop.OrderIn(WorkOrderStatus.Completed, dueDate: lastDayOfMarch, completedAt: justInApril),
            shop.OrderIn(WorkOrderStatus.Completed, completedAt: stillInMarch),
            shop.OrderIn(WorkOrderStatus.Completed, other, completedAt: justInApril),
            shop.OrderIn(WorkOrderStatus.Closed, completedAt: justInApril),
            shop.OrderIn(WorkOrderStatus.Closed, other, completedAt: stillInMarch),
            shop.OrderIn(WorkOrderStatus.Cancelled, dueDate: lastDayOfMarch));
    }

    public ValueTask DisposeAsync() => _api?.DisposeAsync() ?? ValueTask.CompletedTask;
}

public sealed class DashboardTests(DashboardApi dashboard) : IClassFixture<DashboardApi>
{
    private const string Url = "/api/dashboard";

    public static TheoryData<Role, string> Cards()
    {
        var cards = new TheoryData<Role, string>();
        foreach (var role in new[] { Role.Manager, Role.Technician })
        {
            foreach (var card in new[] { "new", "assigned", "inProgress", "waitingForParts", "overdue", "completedThisMonth" })
            {
                cards.Add(role, card);
            }
        }

        return cards;
    }

    [Fact]
    public async Task Without_a_login_it_returns_401()
    {
        using var client = dashboard.Api.CreateClient();

        using var response = await client.GetAsync(Url, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_manager_gets_the_numbers_of_all_orders()
    {
        var answer = await GetAsync(Role.Manager);

        Assert.Equal(
            ["new:2", "assigned:3", "inProgress:3", "waitingForParts:2"],
            OpenCounts(answer));
        Assert.Equal(4, answer.GetProperty("overdue").GetInt32());
        Assert.Equal(3, answer.GetProperty("completedThisMonth").GetInt32());
    }

    [Fact]
    public async Task A_technician_gets_the_numbers_of_their_own_orders()
    {
        var answer = await GetAsync(Role.Technician);

        Assert.Equal(
            ["new:0", "assigned:2", "inProgress:1", "waitingForParts:1"],
            OpenCounts(answer));
        Assert.Equal(2, answer.GetProperty("overdue").GetInt32());
        Assert.Equal(2, answer.GetProperty("completedThisMonth").GetInt32());
    }

    [Theory]
    [MemberData(nameof(Cards))]
    public async Task Every_number_is_the_total_of_the_list_it_opens(Role role, string card)
    {
        using var client = await ClientAsync(role);
        var answer = await client.GetJsonAsync(Url);

        var (number, filter) = card switch
        {
            "overdue" => (answer.GetProperty("overdue").GetInt32(), "overdue=true"),
            "completedThisMonth" => (
                answer.GetProperty("completedThisMonth").GetInt32(),
                $"completedFrom={answer.GetProperty("monthStart").GetString()}"
                + $"&completedTo={answer.GetProperty("monthEnd").GetString()}"),
            _ => (
                answer.GetProperty("open").EnumerateArray()
                    .Single(open => open.GetProperty("status").GetString() == card)
                    .GetProperty("count").GetInt32(),
                $"status={card}"),
        };

        var list = await client.GetJsonAsync($"{Orders.Url}?{filter}");

        Assert.Equal(list.GetProperty("total").GetInt32(), number);
    }

    [Fact]
    public async Task The_month_is_the_month_at_the_company()
    {
        var answer = await GetAsync(Role.Manager);

        Assert.Equal("2026-04-01", answer.GetProperty("monthStart").GetString());
        Assert.Equal("2026-04-30", answer.GetProperty("monthEnd").GetString());
    }

    private Task<HttpClient> ClientAsync(Role role) =>
        dashboard.Api.CreateClientAsync(role == Role.Manager ? dashboard.Manager : dashboard.Technician);

    private async Task<JsonElement> GetAsync(Role role)
    {
        using var client = await ClientAsync(role);
        return await client.GetJsonAsync(Url);
    }

    private static string[] OpenCounts(JsonElement answer) =>
        [.. answer.GetProperty("open").EnumerateArray()
            .Select(open => $"{open.GetProperty("status").GetString()}:{open.GetProperty("count").GetInt32()}")];
}
