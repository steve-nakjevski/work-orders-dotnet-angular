using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Api.Tests.Time;
using WorkOrders.Api.Tests.WorkOrders;
using WorkOrders.Domain;
using WorkOrders.Infrastructure.Persistence;

namespace WorkOrders.Api.Tests.Dashboard;

/// <summary>
/// One API with a known set of orders. The clock stands at 00:30 on Wednesday 1 April at the company,
/// which is still 31 March in UTC, so a number that used the UTC day or month would be wrong here.
/// The week runs from Monday 30 March to Sunday 5 April. On the Sunday before it the clock changed.
/// </summary>
public sealed class DashboardApi(ApiFixture fixture) : IAsyncLifetime
{
    public static readonly DateTimeOffset Now = new(2026, 3, 31, 22, 30, 0, TimeSpan.Zero);

    private ApiAtFixedTime? _api;

    internal ApiAtFixedTime Api => _api ?? throw new InvalidOperationException("The fixture is not started.");

    internal TestLogin Manager { get; private set; } = null!;

    /// <summary>Jonas Weber, with five open orders.</summary>
    internal TestLogin Technician { get; private set; } = null!;

    /// <summary>Lena Brandt, with seven open orders.</summary>
    internal TestLogin Other { get; private set; } = null!;

    /// <summary>Paul Richter does not work here any more, but one open order is still his.</summary>
    internal TestLogin NotActive { get; private set; } = null!;

    /// <summary>Clara Neumann is a manager now, but two open orders are still hers.</summary>
    internal TestLogin FormerTechnician { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        _api = await ApiAtFixedTime.StartAsync(fixture, "dashboard", Now);
        Manager = await _api.CreateLoginAsync(Role.Manager, "Maria Keller");
        Technician = await _api.CreateLoginAsync(Role.Technician, "Jonas Weber");
        Other = await _api.CreateLoginAsync(Role.Technician, "Lena Brandt");
        NotActive = await _api.CreateLoginAsync(Role.Technician, "Paul Richter", isActive: false);
        FormerTechnician = await _api.CreateLoginAsync(Role.Technician, "Clara Neumann");

        // Two technicians without orders, and one who left without orders.
        await _api.CreateLoginAsync(Role.Technician, "Emil Hartmann");
        await _api.CreateLoginAsync(Role.Technician, "Anna Schubert");
        await _api.CreateLoginAsync(Role.Technician, "Ole Petersen", isActive: false);

        var customer = new Customer("Cafe Lindenhof", "030 5550 142", "office@lindenhof.example.com", "Lindenweg 4, Berlin");
        await _api.SaveAsync(customer);

        // Only used to build orders. They are saved through the API of this fixture, not the shared one.
        var shop = new Shop(fixture, Manager, Technician, customer);
        var sundayBefore = new DateOnly(2026, 3, 29);
        var monday = new DateOnly(2026, 3, 30);
        var lastDayOfMarch = new DateOnly(2026, 3, 31);
        var today = new DateOnly(2026, 4, 1);
        var sunday = new DateOnly(2026, 4, 5);
        var mondayAfter = new DateOnly(2026, 4, 6);

        await _api.SaveAsync(
            shop.OrderIn(WorkOrderStatus.New),
            shop.OrderIn(WorkOrderStatus.New, dueDate: lastDayOfMarch),
            shop.OrderIn(WorkOrderStatus.New, dueDate: mondayAfter),

            shop.OrderIn(WorkOrderStatus.Assigned),
            shop.OrderIn(WorkOrderStatus.Assigned, dueDate: lastDayOfMarch),
            shop.OrderIn(WorkOrderStatus.Assigned, dueDate: new DateOnly(2026, 4, 3)),
            shop.OrderIn(WorkOrderStatus.InProgress, dueDate: today),
            shop.OrderIn(WorkOrderStatus.WaitingForParts, dueDate: new DateOnly(2026, 3, 20)),

            shop.OrderIn(WorkOrderStatus.Assigned, Other),
            shop.OrderIn(WorkOrderStatus.Assigned, Other, dueDate: today),
            shop.OrderIn(WorkOrderStatus.InProgress, Other, dueDate: lastDayOfMarch),
            shop.OrderIn(WorkOrderStatus.InProgress, Other),
            shop.OrderIn(WorkOrderStatus.InProgress, Other, dueDate: sunday),
            shop.OrderIn(WorkOrderStatus.WaitingForParts, Other, dueDate: monday),
            shop.OrderIn(WorkOrderStatus.WaitingForParts, Other),

            shop.OrderIn(WorkOrderStatus.InProgress, NotActive, dueDate: sundayBefore),
            shop.OrderIn(WorkOrderStatus.Assigned, FormerTechnician),
            shop.OrderIn(WorkOrderStatus.WaitingForParts, FormerTechnician, dueDate: new DateOnly(2026, 4, 2)));

        // A finished order is never overdue or due, whatever its due date says.
        // 22:10 UTC on 31 March is 00:10 on 1 April at the company. Three of these orders were late:
        // one of them was due on 31 March, which a rule with the UTC day would call on time.
        var justInApril = new DateTimeOffset(2026, 3, 31, 22, 10, 0, TimeSpan.Zero);
        await _api.SaveAsync(
            shop.OrderIn(WorkOrderStatus.Completed, dueDate: lastDayOfMarch, completedAt: justInApril),
            shop.OrderIn(WorkOrderStatus.Completed, dueDate: today, completedAt: justInApril),
            shop.OrderIn(WorkOrderStatus.Closed, completedAt: justInApril),
            shop.OrderIn(WorkOrderStatus.Completed, Other, completedAt: justInApril),
            shop.OrderIn(WorkOrderStatus.Completed, Other, dueDate: sunday, completedAt: justInApril),
            shop.OrderIn(WorkOrderStatus.Closed, Other, dueDate: monday, completedAt: justInApril),
            shop.OrderIn(WorkOrderStatus.Closed, Other, dueDate: new DateOnly(2026, 3, 20), completedAt: justInApril));

        // 21:50 UTC is 23:50 on 31 March at the company: this week, but not this month.
        var stillInMarch = new DateTimeOffset(2026, 3, 31, 21, 50, 0, TimeSpan.Zero);
        await _api.SaveAsync(
            shop.OrderIn(WorkOrderStatus.Completed, dueDate: lastDayOfMarch, completedAt: stillInMarch),
            shop.OrderIn(WorkOrderStatus.Closed, Other, completedAt: stillInMarch));

        // The two sides of the night from Sunday 29 March to Monday 30 March: 23:30 and 00:30 at the company.
        // That Sunday had 23 hours, so a week of 7 x 24 hours would put the second order into the old week.
        await _api.SaveAsync(
            shop.OrderIn(WorkOrderStatus.Completed, completedAt: new DateTimeOffset(2026, 3, 29, 21, 30, 0, TimeSpan.Zero)),
            shop.OrderIn(WorkOrderStatus.Completed, Other, completedAt: new DateTimeOffset(2026, 3, 29, 22, 30, 0, TimeSpan.Zero)));

        // The week from 16 to 22 March.
        await _api.SaveAsync(
            shop.OrderIn(WorkOrderStatus.Closed, completedAt: new DateTimeOffset(2026, 3, 18, 10, 0, 0, TimeSpan.Zero)),
            shop.OrderIn(WorkOrderStatus.Closed, Other, completedAt: new DateTimeOffset(2026, 3, 19, 10, 0, 0, TimeSpan.Zero)),
            shop.OrderIn(WorkOrderStatus.Completed, Other, completedAt: new DateTimeOffset(2026, 3, 20, 10, 0, 0, TimeSpan.Zero)));

        // Earlier weeks. In winter the company is one hour ahead of UTC, so 22:30 UTC on Sunday 1 March
        // is still that Sunday. The last two orders are 00:30 on Monday 9 February, the first hour of
        // the eight weeks, and 23:30 on the Sunday before, which is in no week.
        var february = new DateTimeOffset(2026, 2, 2, 9, 0, 0, TimeSpan.Zero);
        await _api.SaveAsync(
            shop.OrderIn(
                WorkOrderStatus.Closed, completedAt: new DateTimeOffset(2026, 2, 26, 10, 0, 0, TimeSpan.Zero), createdAt: february),
            shop.OrderIn(
                WorkOrderStatus.Closed, Other, completedAt: new DateTimeOffset(2026, 3, 1, 22, 30, 0, TimeSpan.Zero), createdAt: february),
            shop.OrderIn(
                WorkOrderStatus.Closed, completedAt: new DateTimeOffset(2026, 2, 8, 23, 30, 0, TimeSpan.Zero), createdAt: february),
            shop.OrderIn(
                WorkOrderStatus.Closed, Other, completedAt: new DateTimeOffset(2026, 2, 8, 22, 30, 0, TimeSpan.Zero), createdAt: february),

            shop.OrderIn(WorkOrderStatus.Cancelled, dueDate: lastDayOfMarch));

        await using var scope = _api.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlAsync(
            $"UPDATE users SET role = 'Manager' WHERE id = {FormerTechnician.Id}",
            TestContext.Current.CancellationToken);
    }

    public ValueTask DisposeAsync() => _api?.DisposeAsync() ?? ValueTask.CompletedTask;
}

public sealed class DashboardTests(DashboardApi dashboard) : IClassFixture<DashboardApi>
{
    private const string Url = "/api/dashboard";

    /// <summary>The filter of every link that shows open orders.</summary>
    private const string OpenOrders = "status=new&status=assigned&status=inProgress&status=waitingForParts";

    public static TheoryData<Role, string> Cards()
    {
        var cards = new TheoryData<Role, string>();
        foreach (var role in new[] { Role.Manager, Role.Technician })
        {
            foreach (var card in new[]
            {
                "open", "new", "assigned", "inProgress", "waitingForParts",
                "overdue", "dueThisWeek", "dueToday", "completedThisMonth",
            })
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
            ["new:3", "assigned:6", "inProgress:5", "waitingForParts:4"],
            OpenCounts(answer));
        Assert.Equal(6, answer.GetProperty("overdue").GetInt32());
        Assert.Equal(9, answer.GetProperty("dueThisWeek").GetProperty("count").GetInt32());
        Assert.Equal(2, answer.GetProperty("dueThisWeek").GetProperty("dueToday").GetInt32());
        Assert.Equal(7, answer.GetProperty("completedThisMonth").GetInt32());
        Assert.Equal(5, answer.GetProperty("doneOnTime").GetProperty("withDueDate").GetInt32());
        Assert.Equal(2, answer.GetProperty("doneOnTime").GetProperty("onTime").GetInt32());
        Assert.Equal(
            [
                "2026-02-09 to 2026-02-15: 1",
                "2026-02-16 to 2026-02-22: 0",
                "2026-02-23 to 2026-03-01: 2",
                "2026-03-02 to 2026-03-08: 0",
                "2026-03-09 to 2026-03-15: 0",
                "2026-03-16 to 2026-03-22: 3",
                "2026-03-23 to 2026-03-29: 1",
                "2026-03-30 to 2026-04-05: 10",
            ],
            Weeks(answer));
    }

    [Fact]
    public async Task A_technician_gets_the_numbers_of_their_own_orders()
    {
        var answer = await GetAsync(Role.Technician);

        Assert.Equal(
            ["new:0", "assigned:3", "inProgress:1", "waitingForParts:1"],
            OpenCounts(answer));
        Assert.Equal(2, answer.GetProperty("overdue").GetInt32());
        Assert.Equal(3, answer.GetProperty("dueThisWeek").GetProperty("count").GetInt32());
        Assert.Equal(1, answer.GetProperty("dueThisWeek").GetProperty("dueToday").GetInt32());
        Assert.Equal(3, answer.GetProperty("completedThisMonth").GetInt32());
        Assert.Equal(2, answer.GetProperty("doneOnTime").GetProperty("withDueDate").GetInt32());
        Assert.Equal(1, answer.GetProperty("doneOnTime").GetProperty("onTime").GetInt32());
        Assert.Equal([1, 0, 1, 0, 0, 1, 1, 4], WeekCounts(answer));
    }

    [Fact]
    public async Task A_technician_gets_no_numbers_per_technician()
    {
        var answer = await GetAsync(Role.Technician);

        Assert.Equal(JsonValueKind.Null, answer.GetProperty("openPerTechnician").ValueKind);
    }

    [Theory]
    [MemberData(nameof(Cards))]
    public async Task Every_number_is_the_total_of_the_list_it_opens(Role role, string card)
    {
        using var client = await ClientAsync(role);
        var answer = await client.GetJsonAsync(Url);
        var today = answer.GetProperty("today").GetString();
        var week = answer.GetProperty("dueThisWeek");

        var (number, filter) = card switch
        {
            "open" => (
                answer.GetProperty("open").EnumerateArray().Sum(open => open.GetProperty("count").GetInt32()),
                OpenOrders),
            "overdue" => (answer.GetProperty("overdue").GetInt32(), "overdue=true"),
            "dueThisWeek" => (
                week.GetProperty("count").GetInt32(),
                $"{OpenOrders}&dueFrom={week.GetProperty("from").GetString()}&dueTo={week.GetProperty("to").GetString()}"),
            "dueToday" => (week.GetProperty("dueToday").GetInt32(), $"{OpenOrders}&dueFrom={today}&dueTo={today}"),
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

        Assert.Equal(await TotalAsync(client, filter), number);
    }

    [Theory]
    [InlineData(Role.Manager)]
    [InlineData(Role.Technician)]
    public async Task Every_week_column_is_the_total_of_the_list_it_opens(Role role)
    {
        using var client = await ClientAsync(role);
        var answer = await client.GetJsonAsync(Url);

        var weeks = answer.GetProperty("completedPerWeek").EnumerateArray().ToArray();

        Assert.Equal(8, weeks.Length);
        foreach (var week in weeks)
        {
            var filter = $"completedFrom={week.GetProperty("from").GetString()}&completedTo={week.GetProperty("to").GetString()}";
            Assert.Equal(await TotalAsync(client, filter), week.GetProperty("count").GetInt32());
        }
    }

    [Fact]
    public async Task Every_technician_bar_is_the_total_of_the_list_it_opens()
    {
        using var client = await ClientAsync(Role.Manager);
        var answer = await client.GetJsonAsync(Url);

        var bars = answer.GetProperty("openPerTechnician").EnumerateArray().ToArray();

        Assert.NotEmpty(bars);
        foreach (var bar in bars)
        {
            var filter = $"{OpenOrders}&technicianId={bar.GetProperty("technicianId").GetString()}";
            Assert.Equal(await TotalAsync(client, filter), bar.GetProperty("count").GetInt32());
        }
    }

    [Fact]
    public async Task The_technician_with_the_most_open_orders_comes_first_and_one_without_orders_has_0()
    {
        var answer = await GetAsync(Role.Manager);

        // Ole Petersen left and holds no order, so he has no bar.
        Assert.Equal(
            ["Lena Brandt: 7", "Jonas Weber: 5", "Clara Neumann: 2", "Paul Richter: 1", "Anna Schubert: 0", "Emil Hartmann: 0"],
            Bars(answer));
    }

    [Fact]
    public async Task A_technician_who_left_and_a_user_who_is_a_manager_now_keep_the_bar_of_their_open_orders()
    {
        using var client = await ClientAsync(Role.Manager);
        var answer = await client.GetJsonAsync(Url);
        var bars = answer.GetProperty("openPerTechnician").EnumerateArray().ToDictionary(
            bar => bar.GetProperty("technicianId").GetGuid(),
            bar => bar.GetProperty("count").GetInt32());

        foreach (var holder in new[] { dashboard.NotActive, dashboard.FormerTechnician })
        {
            var total = await TotalAsync(client, $"{OpenOrders}&technicianId={holder.Id}");

            Assert.NotEqual(0, total);
            Assert.Equal(total, bars[holder.Id]);
        }

        // Without these two bars, the bars and the orders without a technician would not add up to the open orders.
        var open = answer.GetProperty("open").EnumerateArray().ToDictionary(
            count => count.GetProperty("status").GetString()!,
            count => count.GetProperty("count").GetInt32());
        Assert.Equal(open.Values.Sum(), open["new"] + bars.Values.Sum());
    }

    [Theory]
    [InlineData(Role.Manager)]
    [InlineData(Role.Technician)]
    public async Task Needs_attention_has_the_first_rows_with_a_due_date_of_the_list_sorted_by_due_date(Role role)
    {
        using var client = await ClientAsync(role);
        var answer = await client.GetJsonAsync(Url);

        var list = await client.GetJsonAsync($"{Orders.Url}?{OpenOrders}&sort=dueDate&direction=asc&pageSize=100");

        var expected = list.GetProperty("items").EnumerateArray()
            .Where(row => row.GetProperty("dueDate").ValueKind != JsonValueKind.Null)
            .Take(5)
            .Select(row => row.GetRawText());
        Assert.Equal(expected, answer.GetProperty("needsAttention").EnumerateArray().Select(row => row.GetRawText()));
    }

    [Fact]
    public async Task Needs_attention_has_the_five_orders_with_the_earliest_due_date()
    {
        var answer = await GetAsync(Role.Manager);

        // Three open orders are due on 31 March. The third one is the sixth row and stays out.
        Assert.Equal(
            ["2026-03-20", "2026-03-29", "2026-03-30", "2026-03-31", "2026-03-31"],
            DueDates(answer));
    }

    [Fact]
    public async Task Needs_attention_of_a_technician_has_only_their_own_orders_with_a_due_date()
    {
        var answer = await GetAsync(Role.Technician);

        // The fifth open order of this technician has no due date, so four rows are left.
        Assert.Equal(["2026-03-20", "2026-03-31", "2026-04-01", "2026-04-03"], DueDates(answer));
        Assert.All(
            answer.GetProperty("needsAttention").EnumerateArray(),
            row => Assert.Equal(dashboard.Technician.Id, row.GetProperty("technicianId").GetGuid()));
    }

    [Fact]
    public async Task The_orders_that_were_not_on_time_are_the_late_orders_of_the_monthly_report()
    {
        using var client = await ClientAsync(Role.Manager);
        var answer = await client.GetJsonAsync(Url);

        var late = (await ReportRowsAsync(answer)).Sum(row => row.GetProperty("late").GetInt32());

        Assert.Equal(3, late);
        Assert.Equal(late, NotOnTime(answer));
    }

    [Fact]
    public async Task The_orders_of_a_technician_that_were_not_on_time_are_the_late_orders_of_their_report_row()
    {
        var answer = await GetAsync(Role.Technician);

        var late = (await ReportRowsAsync(answer))
            .Single(row => row.GetProperty("technicianId").GetGuid() == dashboard.Technician.Id)
            .GetProperty("late").GetInt32();

        Assert.Equal(1, late);
        Assert.Equal(late, NotOnTime(answer));
    }

    [Fact]
    public async Task The_day_the_week_and_the_month_are_those_at_the_company()
    {
        var answer = await GetAsync(Role.Manager);

        Assert.Equal("2026-04-01", answer.GetProperty("today").GetString());
        Assert.Equal("2026-03-30", answer.GetProperty("dueThisWeek").GetProperty("from").GetString());
        Assert.Equal("2026-04-05", answer.GetProperty("dueThisWeek").GetProperty("to").GetString());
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

    /// <summary>The monthly report of the month of the dashboard. Only a manager may read it.</summary>
    private async Task<JsonElement[]> ReportRowsAsync(JsonElement answer)
    {
        var month = DateOnly.Parse(answer.GetProperty("monthStart").GetString()!);
        using var client = await ClientAsync(Role.Manager);
        var report = await client.GetJsonAsync($"/api/reports/monthly?year={month.Year}&month={month.Month}");

        return [.. report.GetProperty("rows").EnumerateArray()];
    }

    private static async Task<int> TotalAsync(HttpClient client, string filter)
    {
        var list = await client.GetJsonAsync($"{Orders.Url}?{filter}");
        return list.GetProperty("total").GetInt32();
    }

    private static int NotOnTime(JsonElement answer)
    {
        var done = answer.GetProperty("doneOnTime");
        return done.GetProperty("withDueDate").GetInt32() - done.GetProperty("onTime").GetInt32();
    }

    private static string[] OpenCounts(JsonElement answer) =>
        [.. answer.GetProperty("open").EnumerateArray()
            .Select(open => $"{open.GetProperty("status").GetString()}:{open.GetProperty("count").GetInt32()}")];

    private static string[] Weeks(JsonElement answer) =>
        [.. answer.GetProperty("completedPerWeek").EnumerateArray().Select(week =>
            $"{week.GetProperty("from").GetString()} to {week.GetProperty("to").GetString()}: {week.GetProperty("count").GetInt32()}")];

    private static int[] WeekCounts(JsonElement answer) =>
        [.. answer.GetProperty("completedPerWeek").EnumerateArray().Select(week => week.GetProperty("count").GetInt32())];

    private static string[] Bars(JsonElement answer) =>
        [.. answer.GetProperty("openPerTechnician").EnumerateArray()
            .Select(bar => $"{bar.GetProperty("name").GetString()}: {bar.GetProperty("count").GetInt32()}")];

    private static string[] DueDates(JsonElement answer) =>
        [.. answer.GetProperty("needsAttention").EnumerateArray().Select(row => row.GetProperty("dueDate").GetString()!)];
}
