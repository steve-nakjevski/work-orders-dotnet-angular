using System.Globalization;
using System.Text.Json;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Api.Tests.Time;
using WorkOrders.Api.Tests.WorkOrders;
using WorkOrders.Domain;
using static WorkOrders.Api.Tests.Dashboard.DashboardAnswer;

namespace WorkOrders.Api.Tests.Dashboard;

/// <summary>
/// The moments where a day, a week, a month or a year ends at the company.
/// Every test has its own database and its own clock, so it counts nothing but its own orders.
/// </summary>
public sealed class DashboardEdgeTests(ApiFixture fixture)
{
    /// <summary>
    /// 23:30 on Sunday 5 April 2026 and 00:30 on the Monday after it. The order that is 45 minutes old
    /// at the second moment was completed at 23:45 on Sunday, so it stays in the old week.
    /// </summary>
    [Theory]
    [InlineData("dashboard_sunday", "2026-04-05T21:30:00Z", "2026-04-05", "2026-03-30 to 2026-04-05: 2, today 1", 1,
        new[] { "2026-03-23 to 2026-03-29: 0", "2026-03-30 to 2026-04-05: 2" })]
    [InlineData("dashboard_monday", "2026-04-05T22:30:00Z", "2026-04-06", "2026-04-06 to 2026-04-12: 1, today 1", 2,
        new[] { "2026-03-30 to 2026-04-05: 1", "2026-04-06 to 2026-04-12: 1" })]
    public async Task A_new_week_starts_at_midnight_after_Sunday(
        string database, string now, string today, string dueThisWeek, int overdue, string[] lastWeeks)
    {
        await using var api = await ApiAtFixedTime.StartAsync(fixture, database, Time(now));
        var shop = await ShopAsync(api);
        await api.SaveAsync(AroundMidnight(shop, Time(now), sunday: new DateOnly(2026, 4, 5)));

        var answer = await GetAsync(api, shop.Manager);

        Assert.Equal(today, answer.GetProperty("today").GetString());
        Assert.Equal(dueThisWeek, DueThisWeek(answer));
        Assert.Equal(overdue, answer.GetProperty("overdue").GetInt32());
        Assert.Equal(lastWeeks, Weeks(answer)[^lastWeeks.Length..]);
    }

    /// <summary>
    /// The same night one week earlier. On Sunday 29 March 2026 the clock changed, so that day had 23 hours
    /// and the week from 23 to 29 March starts in winter time and ends in summer time.
    /// </summary>
    [Theory]
    [InlineData("dashboard_short_sunday", "2026-03-29T21:30:00Z", "2026-03-29", "2026-03-23 to 2026-03-29: 2, today 1", 1,
        new[] { "2026-03-16 to 2026-03-22: 1", "2026-03-23 to 2026-03-29: 3" })]
    [InlineData("dashboard_monday_after_it", "2026-03-29T22:30:00Z", "2026-03-30", "2026-03-30 to 2026-04-05: 1, today 1", 2,
        new[] { "2026-03-16 to 2026-03-22: 1", "2026-03-23 to 2026-03-29: 2", "2026-03-30 to 2026-04-05: 1" })]
    public async Task A_new_week_starts_at_midnight_after_the_Sunday_of_the_clock_change(
        string database, string now, string today, string dueThisWeek, int overdue, string[] lastWeeks)
    {
        await using var api = await ApiAtFixedTime.StartAsync(fixture, database, Time(now));
        var shop = await ShopAsync(api);
        await api.SaveAsync(AroundMidnight(shop, Time(now), sunday: new DateOnly(2026, 3, 29)));

        // The other end of that week, in winter time: 22:30 UTC is 23:30 on Sunday 22 March at the company,
        // and 23:30 UTC is 00:30 on Monday. A week of 7 x 24 hours would put both orders into the same week.
        await api.SaveAsync(
            shop.OrderIn(WorkOrderStatus.Completed, completedAt: Time("2026-03-22T22:30:00Z")),
            shop.OrderIn(WorkOrderStatus.Completed, completedAt: Time("2026-03-22T23:30:00Z")));

        var answer = await GetAsync(api, shop.Manager);

        Assert.Equal(today, answer.GetProperty("today").GetString());
        Assert.Equal(dueThisWeek, DueThisWeek(answer));
        Assert.Equal(overdue, answer.GetProperty("overdue").GetInt32());
        Assert.Equal(lastWeeks, Weeks(answer)[^lastWeeks.Length..]);
    }

    /// <summary>00:30 on Friday 1 January 2027 at the company. In UTC it is still 2026.</summary>
    [Fact]
    public async Task At_New_Year_the_week_started_in_the_old_year_and_the_month_is_January()
    {
        await using var api = await ApiAtFixedTime.StartAsync(fixture, "dashboard_new_year", Time("2026-12-31T23:30:00Z"));
        var shop = await ShopAsync(api);
        var lastDayOfTheYear = new DateOnly(2026, 12, 31);
        await api.SaveAsync(
            shop.OrderIn(WorkOrderStatus.Assigned, dueDate: lastDayOfTheYear),
            shop.OrderIn(WorkOrderStatus.InProgress, dueDate: new DateOnly(2027, 1, 3)),
            shop.OrderIn(WorkOrderStatus.New, dueDate: new DateOnly(2027, 1, 4)),

            // 23:45 on 31 December: this week, but not this month.
            shop.OrderIn(WorkOrderStatus.Completed, completedAt: Time("2026-12-31T22:45:00Z")),

            // 00:15 on 1 January, one day late. The UTC day would call it on time.
            shop.OrderIn(WorkOrderStatus.Completed, dueDate: lastDayOfTheYear, completedAt: Time("2026-12-31T23:15:00Z")),

            // 00:30 on Monday 9 November, the first hour of the eight weeks.
            shop.OrderIn(WorkOrderStatus.Closed, completedAt: Time("2026-11-08T23:30:00Z")));

        var answer = await GetAsync(api, shop.Manager);

        Assert.Equal("2027-01-01", answer.GetProperty("today").GetString());
        Assert.Equal("2026-12-28 to 2027-01-03: 2, today 0", DueThisWeek(answer));
        Assert.Equal(1, answer.GetProperty("overdue").GetInt32());
        Assert.Equal("2027-01-01", answer.GetProperty("monthStart").GetString());
        Assert.Equal("2027-01-31", answer.GetProperty("monthEnd").GetString());
        Assert.Equal(1, answer.GetProperty("completedThisMonth").GetInt32());
        Assert.Equal("0 of 1", DoneOnTime(answer));
        Assert.Equal(
            [
                "2026-11-09 to 2026-11-15: 1",
                "2026-11-16 to 2026-11-22: 0",
                "2026-11-23 to 2026-11-29: 0",
                "2026-11-30 to 2026-12-06: 0",
                "2026-12-07 to 2026-12-13: 0",
                "2026-12-14 to 2026-12-20: 0",
                "2026-12-21 to 2026-12-27: 0",
                "2026-12-28 to 2027-01-03: 2",
            ],
            Weeks(answer));
    }

    /// <summary>
    /// 23:30 UTC on 13 December 2026 is 00:30 on Monday 14 December in Berlin,
    /// and 18:30 on Sunday 13 December in New York. The same orders give other numbers.
    /// </summary>
    [Theory]
    [InlineData("dashboard_berlin", "Europe/Berlin", "2026-12-14", "2026-12-14 to 2026-12-20: 1, today 1", 1, "0 of 1",
        new[] { "2026-11-30 to 2026-12-06: 0", "2026-12-07 to 2026-12-13: 2", "2026-12-14 to 2026-12-20: 0" })]
    [InlineData("dashboard_new_york", "America/New_York", "2026-12-13", "2026-12-07 to 2026-12-13: 1, today 1", 0, "1 of 1",
        new[] { "2026-11-30 to 2026-12-06: 1", "2026-12-07 to 2026-12-13: 1" })]
    public async Task The_day_and_the_week_are_those_of_the_time_zone_of_the_company(
        string database, string timeZone, string today, string dueThisWeek, int overdue, string doneOnTime, string[] lastWeeks)
    {
        var now = Time("2026-12-13T23:30:00Z");
        await using var api = await ApiAtFixedTime.StartAsync(fixture, database, now, timeZone);
        var shop = await ShopAsync(api);
        await api.SaveAsync(
            shop.OrderIn(WorkOrderStatus.Assigned, dueDate: new DateOnly(2026, 12, 13)),
            shop.OrderIn(WorkOrderStatus.InProgress, dueDate: new DateOnly(2026, 12, 14)),

            // 23:45 on Sunday in Berlin, 17:45 on the same Sunday in New York.
            shop.OrderIn(WorkOrderStatus.Completed, completedAt: now.AddMinutes(-45)),

            // 04:00 on Monday 7 December in Berlin, one day late.
            // 22:00 on Sunday 6 December in New York, on time and one week earlier.
            shop.OrderIn(
                WorkOrderStatus.Completed, dueDate: new DateOnly(2026, 12, 6), completedAt: Time("2026-12-07T03:00:00Z")));

        var answer = await GetAsync(api, shop.Manager);

        Assert.Equal(today, answer.GetProperty("today").GetString());
        Assert.Equal(dueThisWeek, DueThisWeek(answer));
        Assert.Equal(overdue, answer.GetProperty("overdue").GetInt32());
        Assert.Equal(doneOnTime, DoneOnTime(answer));
        Assert.Equal(lastWeeks, Weeks(answer)[^lastWeeks.Length..]);
    }

    /// <summary>
    /// The orders for the week chart and for the month are read together, up to the later end of the two.
    /// A completion after now needs a server clock that was wrong, but the number must still be the total of its list.
    /// </summary>
    [Theory]
    [InlineData("dashboard_month_ends_last", "2026-04-01T10:00:00Z", 2, 1)]
    [InlineData("dashboard_week_ends_last", "2026-03-30T10:00:00Z", 0, 1)]
    public async Task An_order_completed_after_now_is_counted_as_in_the_list(
        string database, string now, int completedThisMonth, int completedThisWeek)
    {
        await using var api = await ApiAtFixedTime.StartAsync(fixture, database, Time(now));
        var shop = await ShopAsync(api);

        // In both cases the week ends on 5 April. The month ends on 30 April or on 31 March.
        await api.SaveAsync(
            shop.OrderIn(WorkOrderStatus.Completed, completedAt: Time("2026-04-03T10:00:00Z")),
            shop.OrderIn(WorkOrderStatus.Completed, completedAt: Time("2026-04-10T10:00:00Z")));

        using var client = await api.CreateClientAsync(shop.Manager);
        var answer = await client.GetJsonAsync(Url);
        var month = await client.GetJsonAsync(
            $"{Orders.Url}?completedFrom={answer.GetProperty("monthStart").GetString()}"
            + $"&completedTo={answer.GetProperty("monthEnd").GetString()}");
        var week = await client.GetJsonAsync($"{Orders.Url}?completedFrom=2026-03-30&completedTo=2026-04-05");

        Assert.Equal(completedThisMonth, answer.GetProperty("completedThisMonth").GetInt32());
        Assert.Equal(completedThisMonth, month.GetProperty("total").GetInt32());
        Assert.Equal(completedThisWeek, WeekCounts(answer)[^1]);
        Assert.Equal(completedThisWeek, week.GetProperty("total").GetInt32());
    }

    /// <summary>Wednesday 17 June 2026. An order due in more than a week doesn't need attention yet.</summary>
    [Fact]
    public async Task Needs_attention_ends_seven_days_after_today()
    {
        await using var api = await ApiAtFixedTime.StartAsync(fixture, "dashboard_seven_days", Time("2026-06-17T10:00:00Z"));
        var shop = await ShopAsync(api);
        var today = new DateOnly(2026, 6, 17);
        await api.SaveAsync(
            shop.OrderIn(WorkOrderStatus.Assigned, dueDate: today.AddDays(8)),
            shop.OrderIn(WorkOrderStatus.InProgress, dueDate: today.AddDays(7)),
            shop.OrderIn(WorkOrderStatus.New),
            shop.OrderIn(WorkOrderStatus.WaitingForParts, dueDate: today.AddDays(-30)),
            shop.OrderIn(WorkOrderStatus.Completed, dueDate: today, completedAt: Time("2026-06-17T09:00:00Z")));

        var answer = await GetAsync(api, shop.Manager);

        Assert.Equal(["2026-05-18", "2026-06-24"], DueDates(answer));
    }

    [Fact]
    public async Task A_company_without_orders_gets_a_0_for_every_number()
    {
        await using var api = await ApiAtFixedTime.StartAsync(fixture, "dashboard_no_orders", Time("2026-06-17T10:00:00Z"));
        var manager = await api.CreateLoginAsync(Role.Manager, "Maria Keller");
        await api.CreateLoginAsync(Role.Technician, "Jonas Weber");
        await api.CreateLoginAsync(Role.Technician, "Anna Schubert");
        await api.CreateLoginAsync(Role.Technician, "Paul Richter", isActive: false);

        var answer = await GetAsync(api, manager);

        Assert.Equal(["new:0", "assigned:0", "inProgress:0", "waitingForParts:0"], OpenCounts(answer));
        Assert.Equal(0, answer.GetProperty("overdue").GetInt32());
        Assert.Equal("2026-06-15 to 2026-06-21: 0, today 0", DueThisWeek(answer));
        Assert.Equal(0, answer.GetProperty("completedThisMonth").GetInt32());
        Assert.Equal("0 of 0", DoneOnTime(answer));
        Assert.Equal([0, 0, 0, 0, 0, 0, 0, 0], WeekCounts(answer));
        Assert.Empty(answer.GetProperty("needsAttention").EnumerateArray());

        // Paul Richter left and holds no order, so he has no bar.
        Assert.Equal(["Anna Schubert: 0", "Jonas Weber: 0"], Bars(answer));
    }

    /// <summary>
    /// Three open orders, due on the Saturday, the Sunday and the Monday around the night after this Sunday,
    /// and two completed orders: one is 45 minutes old and one 15 minutes.
    /// </summary>
    private static WorkOrder[] AroundMidnight(Shop shop, DateTimeOffset now, DateOnly sunday) =>
    [
        shop.OrderIn(WorkOrderStatus.Assigned, dueDate: sunday.AddDays(-1)),
        shop.OrderIn(WorkOrderStatus.InProgress, dueDate: sunday),
        shop.OrderIn(WorkOrderStatus.New, dueDate: sunday.AddDays(1)),
        shop.OrderIn(WorkOrderStatus.Completed, completedAt: now.AddMinutes(-45)),
        shop.OrderIn(WorkOrderStatus.Completed, completedAt: now.AddMinutes(-15)),
    ];

    /// <summary>A manager, a technician and a customer in this API. The shop only builds the orders, the API saves them.</summary>
    private async Task<Shop> ShopAsync(ApiAtFixedTime api)
    {
        var customer = new Customer("Cafe Lindenhof", "030 5550 142", "office@lindenhof.example.com", "Lindenweg 4, Berlin");
        await api.SaveAsync(customer);

        return new Shop(
            fixture,
            await api.CreateLoginAsync(Role.Manager, "Maria Keller"),
            await api.CreateLoginAsync(Role.Technician, "Jonas Weber"),
            customer);
    }

    private static async Task<JsonElement> GetAsync(ApiAtFixedTime api, TestLogin login)
    {
        using var client = await api.CreateClientAsync(login);
        return await client.GetJsonAsync(Url);
    }

    private static DateTimeOffset Time(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture);
}
