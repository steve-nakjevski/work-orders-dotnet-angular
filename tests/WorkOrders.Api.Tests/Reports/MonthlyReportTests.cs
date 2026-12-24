using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Api.Tests.Time;
using WorkOrders.Api.Tests.WorkOrders;
using WorkOrders.Domain;
using WorkOrders.Infrastructure.Persistence;

namespace WorkOrders.Api.Tests.Reports;

/// <summary>
/// One API on its own database. The clock stands at 00:30 on 1 April at the company, which is still
/// 31 March in UTC. Each test brings its own technicians and orders and reads their rows.
/// </summary>
public sealed class ReportApi(ApiFixture fixture) : IAsyncLifetime
{
    public static readonly DateTimeOffset Now = new(2026, 3, 31, 22, 30, 0, TimeSpan.Zero);

    private ApiAtFixedTime? _api;

    internal ApiAtFixedTime Api => _api ?? throw new InvalidOperationException("The fixture is not started.");

    internal TestLogin Manager { get; private set; } = null!;

    internal Customer Customer { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        _api = await ApiAtFixedTime.StartAsync(fixture, "monthly_report", Now);
        Manager = await _api.CreateLoginAsync(Role.Manager, "Maria Keller");
        Customer = new Customer("Cafe Lindenhof", "030 5550 142", "office@lindenhof.example.com", "Lindenweg 4, Berlin");
        await _api.SaveAsync(Customer);
    }

    public ValueTask DisposeAsync() => _api?.DisposeAsync() ?? ValueTask.CompletedTask;
}

public sealed class MonthlyReportTests(ReportApi report) : IClassFixture<ReportApi>
{
    private const string Url = "/api/reports/monthly";

    private static readonly (LineKind Kind, decimal Quantity, decimal UnitPrice)[] OneHour = [(LineKind.Labour, 1m, 50m)];

    [Fact]
    public async Task Without_a_login_it_returns_401()
    {
        using var client = report.Api.CreateClient();

        using var response = await client.GetAsync(Url, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_technician_gets_403()
    {
        var technician = await TechnicianAsync("Jonas Weber");
        using var client = await report.Api.CreateClientAsync(technician);

        using var response = await client.GetAsync($"{Url}?year=2026&month=3", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("auth.forbidden", await response.ReadCodeAsync());
    }

    // The clock changes on 29 March and on 25 October 2026. Both months start with one offset and end with the other.
    [Theory]
    [InlineData(2026, 3, "2026-02-28T22:59:00Z", "2026-02-28T23:00:00Z", "2026-03-31T21:59:00Z", "2026-03-31T22:00:00Z")]
    [InlineData(2026, 10, "2026-09-30T21:59:00Z", "2026-09-30T22:00:00Z", "2026-10-31T22:59:00Z", "2026-10-31T23:00:00Z")]
    public async Task A_month_runs_from_midnight_to_midnight_at_the_company(
        int year, int month, string before, string first, string last, string after)
    {
        var technician = await TechnicianAsync("Jonas Weber");
        await report.Api.SaveAsync(
            Done(technician, Time(before)),
            Done(technician, Time(first)),
            Done(technician, Time(last)),
            Done(technician, Time(after)));

        var thisMonth = new DateOnly(year, month, 1);
        Assert.Equal(1, Completed(await RowAsync(technician, thisMonth.AddMonths(-1))));
        Assert.Equal(2, Completed(await RowAsync(technician, thisMonth)));
        Assert.Equal(1, Completed(await RowAsync(technician, thisMonth.AddMonths(1))));
    }

    [Fact]
    public async Task Completed_and_closed_orders_count_and_no_others()
    {
        var technician = await TechnicianAsync("Jonas Weber");
        var inMay = At(2021, 5, 12);
        var cancelled = Started(technician, inMay);
        Shop.Must(cancelled.ChangeStatus(StatusAction.Cancel, "The customer bought a new machine", report.Manager.User, inMay));
        await report.Api.SaveAsync(
            Done(technician, inMay),
            Done(technician, inMay, close: true),
            Started(technician, inMay),
            cancelled);

        Assert.Equal(2, Completed(await RowAsync(technician, 2021, 5)));
    }

    [Fact]
    public async Task A_reopened_order_does_not_count_until_it_is_completed_again()
    {
        var technician = await TechnicianAsync("Jonas Weber");
        var reopened = Done(technician, At(2021, 6, 10));
        Shop.Must(reopened.ChangeStatus(StatusAction.Reopen, "The pump leaks again", report.Manager.User, At(2021, 6, 11)));
        var completedAgain = Done(technician, At(2021, 6, 10));
        Shop.Must(completedAgain.ChangeStatus(StatusAction.Reopen, "The pump leaks again", report.Manager.User, At(2021, 6, 11)));
        Shop.Must(completedAgain.ChangeStatus(StatusAction.Complete, null, technician.User, At(2021, 7, 2)));
        await report.Api.SaveAsync(reopened, completedAgain);

        Assert.Equal(0, Completed(await RowAsync(technician, 2021, 6)));
        Assert.Equal(1, Completed(await RowAsync(technician, 2021, 7)));
    }

    [Fact]
    public async Task An_order_with_several_lines_counts_once_and_each_line_is_rounded_before_adding()
    {
        var technician = await TechnicianAsync("Jonas Weber");
        var created = At(2021, 8, 2);

        // 1.5 x 0.33 is 0.495. Each line rounds to 0.50, so the total is 1.00. Rounding the sum would give 0.99.
        var manyLines = Done(
            technician, created.AddHours(10), createdAt: created,
            lines:
            [
                (LineKind.Labour, 1.5m, 0.33m), (LineKind.Labour, 1.5m, 0.33m), (LineKind.Labour, 2m, 40m),
                (LineKind.Part, 1.5m, 0.33m), (LineKind.Part, 3m, 12.5m),
            ]);
        var oneLine = Done(technician, created.AddHours(20), createdAt: created, lines: [(LineKind.Labour, 1m, 50m)]);
        await report.Api.SaveAsync(manyLines, oneLine);

        var row = await RowAsync(technician, 2021, 8);

        Assert.Equal(2, Completed(row));

        // One order took 10 hours and one 20. Counted by line, the average would be 11.7.
        Assert.Equal(15.0m, row.GetProperty("averageHours").GetDecimal());
        Assert.Equal(131.00m, row.GetProperty("labourTotal").GetDecimal());
        Assert.Equal(38.00m, row.GetProperty("partsTotal").GetDecimal());
    }

    [Fact]
    public async Task The_totals_are_the_totals_of_the_details_pages_added_up()
    {
        var technician = await TechnicianAsync("Jonas Weber");
        var orders = new[]
        {
            Done(technician, At(2021, 9, 3), lines: [(LineKind.Labour, 0.75m, 59.99m), (LineKind.Part, 0.35m, 0.99m)]),
            Done(technician, At(2021, 9, 4), lines: [(LineKind.Labour, 2.25m, 48m), (LineKind.Part, 0.01m, 0.5m)]),
        };
        await report.Api.SaveAsync(orders);

        var row = await RowAsync(technician, 2021, 9);

        Assert.Equal(orders.Sum(order => order.LabourTotal), row.GetProperty("labourTotal").GetDecimal());
        Assert.Equal(orders.Sum(order => order.PartsTotal), row.GetProperty("partsTotal").GetDecimal());
    }

    [Fact]
    public async Task The_average_is_in_hours_with_one_decimal()
    {
        var technician = await TechnicianAsync("Jonas Weber");
        var created = At(2021, 10, 4);
        await report.Api.SaveAsync(
            Done(technician, created.AddHours(30), createdAt: created),
            Done(technician, created.AddHours(31.5), createdAt: created));

        var row = await RowAsync(technician, 2021, 10);

        // 30.75 hours, and a half rounds up.
        Assert.Equal("30.8", row.GetProperty("averageHours").GetRawText());
    }

    [Fact]
    public async Task Late_means_completed_on_a_later_day_at_the_company_than_the_due_date()
    {
        var onTime = await TechnicianAsync("Jonas Weber");
        var late = await TechnicianAsync("Lena Brandt");
        var dueDate = new DateOnly(2021, 11, 15);

        await report.Api.SaveAsync(
            Done(onTime, At(2021, 11, 14), dueDate),

            // 23:30 at the company on the due date.
            Done(onTime, new DateTimeOffset(2021, 11, 15, 22, 30, 0, TimeSpan.Zero), dueDate),
            Done(onTime, At(2021, 11, 20), dueDate: null),

            // 00:30 at the company on the next day. In UTC it is still the due date.
            Done(late, new DateTimeOffset(2021, 11, 15, 23, 30, 0, TimeSpan.Zero), dueDate),
            Done(late, At(2021, 11, 16), dueDate),
            Done(late, At(2021, 11, 15), dueDate));

        var onTimeRow = await RowAsync(onTime, 2021, 11);
        var lateRow = await RowAsync(late, 2021, 11);

        Assert.Equal((3, 0), (Completed(onTimeRow), onTimeRow.GetProperty("late").GetInt32()));
        Assert.Equal((3, 2), (Completed(lateRow), lateRow.GetProperty("late").GetInt32()));
    }

    [Fact]
    public async Task An_active_technician_without_completed_orders_has_zeros_and_no_average()
    {
        var technician = await TechnicianAsync("Jonas Weber");

        var row = await RowAsync(technician, 2021, 12);

        Assert.Equal(technician.Id, row.GetProperty("technicianId").GetGuid());
        Assert.Equal("Jonas Weber", row.GetProperty("technicianName").GetString());
        Assert.Equal(0, Completed(row));
        Assert.Equal(JsonValueKind.Null, row.GetProperty("averageHours").ValueKind);
        Assert.Equal(0, row.GetProperty("late").GetInt32());
        Assert.Equal(0m, row.GetProperty("labourTotal").GetDecimal());
        Assert.Equal(0m, row.GetProperty("partsTotal").GetDecimal());
    }

    [Fact]
    public async Task An_inactive_technician_is_in_the_report_only_for_a_month_with_completed_orders()
    {
        var inactive = await report.Api.CreateLoginAsync(Role.Technician, "Paul Richter", isActive: false);
        await report.Api.SaveAsync(Done(inactive, At(2022, 1, 12)));

        Assert.Equal(1, Completed(await RowAsync(inactive, 2022, 1)));
        Assert.DoesNotContain(await RowsAsync(2022, 2), row => IsOf(row, inactive));
    }

    [Fact]
    public async Task A_manager_is_in_the_report_only_with_orders_completed_as_a_technician()
    {
        var formerTechnician = await TechnicianAsync("Eva Sommer");
        await report.Api.SaveAsync(Done(formerTechnician, At(2022, 3, 9)));
        await using (var scope = report.Api.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.ExecuteSqlAsync(
                $"UPDATE users SET role = 'Manager' WHERE id = {formerTechnician.Id}",
                TestContext.Current.CancellationToken);
        }

        Assert.Equal(1, Completed(await RowAsync(formerTechnician, 2022, 3)));
        var nextMonth = await RowsAsync(2022, 4);
        Assert.DoesNotContain(nextMonth, row => IsOf(row, formerTechnician));
        Assert.DoesNotContain(nextMonth, row => row.GetProperty("technicianId").GetGuid() == report.Manager.Id);
    }

    [Fact]
    public async Task The_rows_are_in_the_order_of_the_names()
    {
        await TechnicianAsync("Zoe Albers");
        await TechnicianAsync("Anton Ziegler");

        var names = (await RowsAsync(2022, 5)).Select(row => row.GetProperty("technicianName").GetString()).ToList();

        Assert.Equal(names.Order(StringComparer.Ordinal), names);
        Assert.Contains("Zoe Albers", names);
    }

    [Fact]
    public async Task The_orders_of_a_row_are_the_orders_of_the_list_for_that_technician_and_month()
    {
        var jonas = await TechnicianAsync("Jonas Weber");
        var lena = await TechnicianAsync("Lena Brandt");
        await report.Api.SaveAsync(
            Done(jonas, new DateTimeOffset(2022, 5, 31, 22, 30, 0, TimeSpan.Zero)),
            Done(jonas, At(2022, 6, 1)),
            Done(jonas, At(2022, 6, 30), close: true),
            Done(jonas, new DateTimeOffset(2022, 6, 30, 22, 30, 0, TimeSpan.Zero)),
            Done(lena, At(2022, 6, 15)));

        using var client = await report.Api.CreateClientAsync(report.Manager);
        var rows = await RowsAsync(2022, 6);

        Assert.Equal(3, Completed(rows.Single(row => IsOf(row, jonas))));
        foreach (var row in rows)
        {
            var list = await client.GetJsonAsync(
                $"{Orders.Url}?technicianId={row.GetProperty("technicianId").GetGuid()}"
                + "&completedFrom=2022-06-01&completedTo=2022-06-30");

            Assert.Equal(list.GetProperty("total").GetInt32(), Completed(row));
        }
    }

    // Its own month: the test above has an order just after midnight on 1 July.
    [Fact]
    public async Task All_rows_together_have_every_order_the_list_shows_for_the_month()
    {
        var active = await TechnicianAsync("Jonas Weber");
        var inactive = await report.Api.CreateLoginAsync(Role.Technician, "Paul Richter", isActive: false);
        await report.Api.SaveAsync(
            Done(active, At(2022, 9, 1)),
            Done(active, At(2022, 9, 20), close: true),
            Done(inactive, At(2022, 9, 21)),
            Done(inactive, At(2022, 10, 1)));

        using var client = await report.Api.CreateClientAsync(report.Manager);
        var list = await client.GetJsonAsync($"{Orders.Url}?completedFrom=2022-09-01&completedTo=2022-09-30");

        Assert.Equal(3, list.GetProperty("total").GetInt32());
        Assert.Equal(3, (await RowsAsync(2022, 9)).Sum(Completed));
    }

    [Fact]
    public async Task The_answer_names_the_month_it_is_for()
    {
        var answer = await GetAsync("?year=2024&month=2");

        Assert.Equal(2024, answer.GetProperty("year").GetInt32());
        Assert.Equal(2, answer.GetProperty("month").GetInt32());
    }

    [Fact]
    public async Task Without_a_year_and_a_month_it_is_the_month_at_the_company_now()
    {
        var technician = await TechnicianAsync("Jonas Weber");
        await report.Api.SaveAsync(
            Done(technician, new DateTimeOffset(2026, 3, 31, 21, 50, 0, TimeSpan.Zero)),
            Done(technician, new DateTimeOffset(2026, 3, 31, 22, 10, 0, TimeSpan.Zero)));

        var answer = await GetAsync(string.Empty);

        Assert.Equal(2026, answer.GetProperty("year").GetInt32());
        Assert.Equal(4, answer.GetProperty("month").GetInt32());
        Assert.Equal(1, Completed(answer.GetProperty("rows").EnumerateArray().Single(row => IsOf(row, technician))));
    }

    [Theory]
    [InlineData("?year=2026&month=0", "month")]
    [InlineData("?year=2026&month=13", "month")]
    [InlineData("?year=1999&month=5", "year")]
    [InlineData("?year=2101&month=5", "year")]
    [InlineData("?year=2026", "month")]
    [InlineData("?month=5", "year")]
    public async Task A_month_that_does_not_exist_returns_400(string query, string field)
    {
        using var client = await report.Api.CreateClientAsync(report.Manager);

        using var response = await client.GetAsync(Url + query, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.ReadErrorsAsync()).TryGetProperty(field, out _));
    }

    [Theory]
    [InlineData("?year=twenty&month=5")]
    [InlineData("?year=2026&month=5.5")]
    public async Task A_year_or_month_that_is_not_a_number_returns_400(string query)
    {
        using var client = await report.Api.CreateClientAsync(report.Manager);

        using var response = await client.GetAsync(Url + query, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("request.invalid", await response.ReadCodeAsync());
    }

    /// <summary>Noon UTC, which is the same day at the company in every month.</summary>
    private static DateTimeOffset At(int year, int month, int day) => new(year, month, day, 12, 0, 0, TimeSpan.Zero);

    private static int Completed(JsonElement row) => row.GetProperty("completed").GetInt32();

    private static bool IsOf(JsonElement row, TestLogin technician) =>
        row.GetProperty("technicianId").GetGuid() == technician.Id;

    private static DateTimeOffset Time(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture);

    private Task<TestLogin> TechnicianAsync(string name) => report.Api.CreateLoginAsync(Role.Technician, name);

    /// <summary>A completed order, not saved yet. It is created two days before it is completed unless the test says when.</summary>
    private WorkOrder Done(
        TestLogin technician,
        DateTimeOffset completedAt,
        DateOnly? dueDate = null,
        DateTimeOffset? createdAt = null,
        bool close = false,
        (LineKind Kind, decimal Quantity, decimal UnitPrice)[]? lines = null)
    {
        var order = Started(technician, createdAt ?? completedAt.AddDays(-2), dueDate);
        foreach (var (kind, quantity, unitPrice) in lines ?? OneHour)
        {
            Shop.Must(order.AddLine(kind, "Work or part", quantity, unitPrice, technician.User));
        }

        Shop.Must(order.ChangeStatus(StatusAction.Complete, null, technician.User, completedAt));
        if (close)
        {
            Shop.Must(order.ChangeStatus(StatusAction.Close, null, report.Manager.User, completedAt));
        }

        return order;
    }

    /// <summary>An order in progress, not saved yet.</summary>
    private WorkOrder Started(TestLogin technician, DateTimeOffset createdAt, DateOnly? dueDate = null)
    {
        var order = WorkOrder.Create(
            report.Customer, "Coffee machine shows error 8", null, "Coffee machine", Priority.Normal, dueDate,
            report.Manager.User, createdAt).Value;
        Shop.Must(order.Assign(technician.User, report.Manager.User, createdAt));
        Shop.Must(order.ChangeStatus(StatusAction.Start, null, technician.User, createdAt));
        return order;
    }

    private async Task<JsonElement> GetAsync(string query)
    {
        using var client = await report.Api.CreateClientAsync(report.Manager);
        return await client.GetJsonAsync(Url + query);
    }

    private async Task<List<JsonElement>> RowsAsync(int year, int month) =>
        [.. (await GetAsync($"?year={year}&month={month}")).GetProperty("rows").EnumerateArray()];

    private Task<JsonElement> RowAsync(TestLogin technician, DateOnly month) => RowAsync(technician, month.Year, month.Month);

    private async Task<JsonElement> RowAsync(TestLogin technician, int year, int month) =>
        (await RowsAsync(year, month)).Single(row => IsOf(row, technician));
}
