using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Api.Tests.Dashboard;
using WorkOrders.Api.Tests.Time;
using WorkOrders.Domain;
using WorkOrders.Infrastructure.Persistence;
using WorkOrders.Infrastructure.Seeding;

namespace WorkOrders.Api.Tests.Seeding;

/// <summary>One API on its own empty database. Starting it in Development applies the migrations and adds the sample data.</summary>
public sealed class SeededApi(ApiFixture fixture) : IAsyncLifetime
{
    private WebApplicationFactory<Program>? _factory;

    public WebApplicationFactory<Program> Factory =>
        _factory ?? throw new InvalidOperationException("The fixture is not started.");

    public async ValueTask InitializeAsync()
    {
        var connectionString = await fixture.CreateDatabaseAsync("seeded");
        _factory = fixture.CreateFactory(connectionString);
        _ = _factory.Server;
    }

    public ValueTask DisposeAsync() => _factory?.DisposeAsync() ?? ValueTask.CompletedTask;
}

public sealed class SampleDataTests(SeededApi api, ApiFixture fixture) : IClassFixture<SeededApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Has_2_managers_5_technicians_40_customers_and_300_orders()
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(2, await db.DomainUsers.CountAsync(user => user.Role == Role.Manager, Cancellation));
        Assert.Equal(5, await db.DomainUsers.CountAsync(user => user.Role == Role.Technician, Cancellation));
        Assert.Equal(7, await db.Users.CountAsync(Cancellation));
        Assert.Equal(40, await db.Customers.CountAsync(Cancellation));
        Assert.Equal(300, await db.WorkOrders.CountAsync(Cancellation));
    }

    [Fact]
    public async Task Every_login_email_is_an_example_address()
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var emails = await db.Users.Select(account => account.Email!).ToListAsync(Cancellation);
        var customerEmails = await db.Customers
            .Where(customer => customer.Email != null)
            .Select(customer => customer.Email!)
            .ToListAsync(Cancellation);

        Assert.All(emails.Concat(customerEmails), email => Assert.EndsWith("example.com", email));
    }

    [Fact]
    public async Task Has_orders_in_every_status()
    {
        var orders = await LoadOrdersAsync();

        foreach (var status in Enum.GetValues<WorkOrderStatus>())
        {
            Assert.Contains(orders, order => order.Status == status);
        }
    }

    [Fact]
    public async Task The_orders_cover_the_last_12_months_up_to_this_week()
    {
        var now = DateTimeOffset.UtcNow;
        var orders = await LoadOrdersAsync();

        Assert.All(orders, order => Assert.InRange(order.CreatedAt, now.AddDays(-366), now));
        Assert.Contains(orders, order => order.CreatedAt < now.AddDays(-330));
        Assert.Contains(orders, order => order.CreatedAt > now.AddDays(-7));
        Assert.Contains(orders, order => order.CompletedAt > now.AddDays(-30));
    }

    [Fact]
    public async Task The_order_numbers_follow_the_creation_dates()
    {
        var orders = await LoadOrdersAsync();

        var byNumber = orders.OrderBy(order => order.Number).Select(order => order.CreatedAt).ToList();

        Assert.Equal(byNumber.Order(), byNumber);
    }

    [Fact]
    public async Task Nothing_in_the_history_is_in_the_future_or_before_the_order()
    {
        var now = DateTimeOffset.UtcNow;
        var orders = await LoadOrdersAsync();

        Assert.All(orders, order =>
            Assert.All(order.History, entry => Assert.InRange(entry.ChangedAt, order.CreatedAt, now)));
    }

    [Fact]
    public async Task Everything_happens_between_8_and_18_at_the_company()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        var orders = await LoadOrdersAsync();

        var times = orders
            .SelectMany(order => order.History.Select(entry => entry.ChangedAt)
                .Concat(order.Notes.Select(note => note.CreatedAt))
                .Append(order.CreatedAt)
                .Append(order.CompletedAt ?? order.CreatedAt))
            .Select(at => TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, zone).DateTime));

        Assert.All(times, time => Assert.InRange(time, new TimeOnly(8, 0), new TimeOnly(18, 0)));
    }

    /// <summary>The shop is closed at these times, so the last thing happened at the closing time before.</summary>
    [Theory]
    [InlineData("early_morning", "2026-03-10T05:30:00Z")]
    [InlineData("late_evening", "2026-03-10T21:15:00Z")]
    [InlineData("just_after_midnight", "2026-07-01T22:05:00Z")]
    [InlineData("just_after_opening", "2026-03-10T07:02:00Z")]
    public async Task Data_created_at_night_has_nothing_in_the_future_or_outside_the_hours(string name, string night)
    {
        var now = DateTimeOffset.Parse(night);
        await using var factory = await CreateSeededAtAsync(name, now);

        var times = await TimesAsync(factory.Services);

        Assert.NotEmpty(times);
        Assert.All(times, at => Assert.True(at <= now, $"{at:u} is after {now:u}."));
        Assert.All(times.Select(CompanyTimeOfDay), time => Assert.InRange(time, new TimeOnly(8, 0), new TimeOnly(18, 0)));
    }

    /// <summary>
    /// The history is sorted by time, so two steps at the same moment could show in the wrong order.
    /// Orders created shortly before the data is made have the least room for their steps.
    /// </summary>
    [Theory]
    [InlineData("steps_after_opening", "2026-03-10T07:02:00Z")]
    [InlineData("steps_first_hour", "2026-03-10T07:40:00Z")]
    [InlineData("steps_midday", "2026-03-10T11:00:00Z")]
    [InlineData("steps_night", "2026-03-10T21:15:00Z")]
    public async Task The_steps_of_one_order_never_happen_at_the_same_moment(string name, string now)
    {
        await using var factory = await CreateSeededAtAsync(name, DateTimeOffset.Parse(now));

        var orders = await LoadOrdersAsync(factory.Services);

        Assert.All(orders, order =>
        {
            var steps = order.History.Select(entry => entry.ChangedAt)
                .Concat(order.Notes.Select(note => note.CreatedAt))
                .ToList();
            Assert.Equal(steps.Count, steps.Distinct().Count());
        });
    }

    [Fact]
    public async Task Some_orders_are_overdue_some_unassigned_and_some_have_no_due_date()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var orders = await LoadOrdersAsync();

        Assert.InRange(orders.Count(order => order.IsOverdue(today)), 5, 60);
        Assert.InRange(orders.Count(order => order.IsOpen && order.AssignedTechnicianId is null), 5, 60);
        Assert.InRange(orders.Count(order => order.DueDate is null), 10, 100);
    }

    /// <summary>A normal shop is late with some orders, not with most of them.</summary>
    [Fact]
    public async Task About_a_quarter_of_the_open_orders_is_overdue()
    {
        var today = CompanyDay(DateTimeOffset.UtcNow);
        var open = (await LoadOrdersAsync()).Where(order => order.IsOpen).ToList();

        var overdue = open.Count(order => order.IsOverdue(today));

        Assert.InRange(overdue, 1, open.Count);
        Assert.InRange((double)overdue / open.Count, 0.15, 0.35);
    }

    /// <summary>
    /// Every day of one week, which is also the start of a month: Monday 1 June 2026 is the first clock.
    /// On that Monday nothing is completed yet, neither this week nor this month.
    /// </summary>
    [Theory]
    [InlineData("monday_morning", "2026-06-01T05:00:00Z", 0)]
    [InlineData("tuesday", "2026-06-02T05:00:00Z", 1)]
    [InlineData("wednesday", "2026-06-03T10:00:00Z", 1)]
    [InlineData("thursday", "2026-06-04T14:00:00Z", 1)]
    [InlineData("friday", "2026-06-05T05:00:00Z", 1)]
    [InlineData("saturday", "2026-06-06T10:00:00Z", 1)]
    [InlineData("sunday_evening", "2026-06-07T18:00:00Z", 1)]
    public async Task The_dashboard_has_completed_orders_on_every_day(string name, string now, int leastThisMonth)
    {
        await using var factory = await CreateSeededAtAsync(name, DateTimeOffset.Parse(now));
        using var client = factory.CreateClient();
        using var login = await client.LoginAsync("manager@example.com", SampleDataSeeder.DemoPassword);

        var numbers = await client.GetJsonAsync(DashboardAnswer.Url);

        var finishedWeeks = DashboardAnswer.WeekCounts(numbers)[..^1];
        Assert.DoesNotContain(0, finishedWeeks);
        Assert.InRange(finishedWeeks[^1], finishedWeeks[..^1].Average() / 2, int.MaxValue);
        Assert.InRange(numbers.GetProperty("completedThisMonth").GetInt32(), leastThisMonth, int.MaxValue);
        Assert.InRange(
            numbers.GetProperty("doneOnTime").GetProperty("withDueDate").GetInt32(), leastThisMonth, int.MaxValue);

        var perStatus = numbers.GetProperty("open").EnumerateArray()
            .Select(status => status.GetProperty("count").GetInt32())
            .ToList();
        var open = perStatus.Sum();
        Assert.InRange(open, 25, 40);
        // Four statuses of the same size would look made up in the status bar.
        Assert.InRange(perStatus.Max(), 2 * perStatus.Min(), int.MaxValue);
        Assert.InRange((double)numbers.GetProperty("overdue").GetInt32() / open, 0.15, 0.35);
    }

    /// <summary>Many repairs need a part, so the parts column of the report is not empty.</summary>
    [Fact]
    public async Task About_half_of_the_finished_orders_have_a_part_line()
    {
        var finished = (await LoadOrdersAsync())
            .Where(order => order.Status is WorkOrderStatus.Completed or WorkOrderStatus.Closed)
            .ToList();

        var withPart = finished.Count(order => order.Lines.Any(line => line.Kind == LineKind.Part));

        Assert.InRange((double)withPart / finished.Count, 0.4, 0.6);
    }

    [Fact]
    public async Task Some_open_orders_have_no_due_date()
    {
        var orders = await LoadOrdersAsync();

        Assert.Contains(orders, order => order.IsOpen && order.DueDate is null);
    }

    [Fact]
    public async Task No_due_date_is_before_the_day_the_order_was_created()
    {
        var orders = await LoadOrdersAsync();

        Assert.All(
            orders.Where(order => order.DueDate is not null),
            order => Assert.True(
                order.DueDate >= CompanyDay(order.CreatedAt),
                $"{order.DueDate} is before {order.CreatedAt:u}."));
    }

    [Fact]
    public async Task One_order_has_a_title_of_the_full_length()
    {
        var orders = await LoadOrdersAsync();

        Assert.Single(orders, order => order.Title.Length == Limits.TitleMax);
    }

    [Fact]
    public async Task Every_technician_has_orders_and_some_customers_are_archived()
    {
        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var orders = await LoadOrdersAsync();

        var technicians = await db.DomainUsers
            .Where(user => user.Role == Role.Technician)
            .Select(user => user.Id)
            .ToListAsync(Cancellation);

        Assert.All(technicians, id => Assert.Contains(orders, order => order.AssignedTechnicianId == id));
        Assert.InRange(await db.Customers.CountAsync(customer => customer.IsArchived, Cancellation), 1, 5);
    }

    [Theory]
    [InlineData("manager@example.com", "manager")]
    [InlineData("technician@example.com", "technician")]
    public async Task The_demo_logins_work(string email, string role)
    {
        using var client = api.Factory.CreateClient();

        using var response = await client.LoginAsync(email, SampleDataSeeder.DemoPassword);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(role, (await response.ReadJsonAsync()).GetProperty("role").GetString());
    }

    [Fact]
    public async Task A_second_run_adds_nothing()
    {
        await api.Factory.Services.SeedSampleDataAsync(Cancellation);

        await using var scope = api.Factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(7, await db.DomainUsers.CountAsync(Cancellation));
        Assert.Equal(300, await db.WorkOrders.CountAsync(Cancellation));
    }

    [Fact]
    public async Task Another_database_gets_the_same_orders()
    {
        var connectionString = await fixture.CreateDatabaseAsync("seeded_again");
        await using var second = fixture.CreateFactory(connectionString);

        var expected = await SummaryAsync(api.Factory.Services);
        var actual = await SummaryAsync(second.Services);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task Is_refused_outside_development_and_demo(string environment)
    {
        var connectionString = await fixture.CreateDatabaseAsync($"not_seeded_{environment.ToLowerInvariant()}");
        await using var factory = fixture.CreateFactory(connectionString, environment);
        await factory.Services.ApplyMigrationsAsync(Cancellation);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => factory.Services.SeedSampleDataAsync(Cancellation));

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.DomainUsers.AnyAsync(Cancellation));
    }

    [Fact]
    public async Task Starting_in_production_adds_no_data()
    {
        var connectionString = await fixture.CreateDatabaseAsync("production_start");
        await using var factory = fixture.CreateFactory(connectionString, environment: "Production");
        _ = factory.Server;
        await factory.Services.ApplyMigrationsAsync(Cancellation);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.DomainUsers.AnyAsync(Cancellation));
    }

    /// <summary>An API with sample data that was made at the given moment.</summary>
    private async Task<WebApplicationFactory<Program>> CreateSeededAtAsync(string name, DateTimeOffset now)
    {
        var connectionString = await fixture.CreateDatabaseAsync($"seeded_{name}");
        return fixture.CreateFactory(connectionString).WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(new FixedTime(now))));
    }

    private Task<List<WorkOrder>> LoadOrdersAsync() => LoadOrdersAsync(api.Factory.Services);

    private static async Task<List<WorkOrder>> LoadOrdersAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.WorkOrders
            .AsNoTracking()
            .Include(order => order.History)
            .Include(order => order.Notes)
            .Include(order => order.Lines)
            .AsSplitQuery()
            .ToListAsync(Cancellation);
    }

    private static DateOnly CompanyDay(DateTimeOffset at) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin")).DateTime);

    private static TimeOnly CompanyTimeOfDay(DateTimeOffset at) =>
        TimeOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin")).DateTime);

    /// <summary>Every moment the sample data has: created, completed, each history entry and each note.</summary>
    private static async Task<List<DateTimeOffset>> TimesAsync(IServiceProvider services)
    {
        var orders = await LoadOrdersAsync(services);
        return orders
            .SelectMany(order => order.History.Select(entry => entry.ChangedAt)
                .Concat(order.Notes.Select(note => note.CreatedAt))
                .Append(order.CreatedAt)
                .Append(order.CompletedAt ?? order.CreatedAt))
            .ToList();
    }

    private static async Task<List<string>> SummaryAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var orders = await db.WorkOrders
            .AsNoTracking()
            .Include(order => order.Lines)
            .OrderBy(order => order.Number)
            .ToListAsync(Cancellation);
        return orders
            .Select(order => $"{order.Number} {order.Title} {order.Status} {order.Priority} {order.Total}")
            .ToList();
    }
}
