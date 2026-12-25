using System.Net;
using System.Text.Json;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Api.Tests.Customers;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.WorkOrders;

public sealed class WorkOrderListTests(ApiFixture fixture)
{
    private const string Url = "/api/work-orders";

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Returns_401_when_not_logged_in()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync(Url, Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("auth.not_logged_in", await response.ReadCodeAsync());
    }

    [Fact]
    public async Task An_item_has_what_the_list_page_shows()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.Order("Dishwasher leaks", Priority.High, new DateOnly(2026, 3, 20));
        Shop.Must(order.Assign(shop.Technician.User, shop.Manager.User, Shop.Now));
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        var page = await client.GetJsonAsync(shop.ListUrl);

        var item = Assert.Single(page.GetProperty("items").EnumerateArray());
        Assert.Equal(order.Id, item.GetProperty("id").GetGuid());
        Assert.Equal($"WO-{order.Number:D6}", item.GetProperty("number").GetString());
        Assert.Equal("Dishwasher leaks", item.GetProperty("title").GetString());
        Assert.Equal(shop.Customer.Id, item.GetProperty("customerId").GetGuid());
        Assert.Equal("Cafe Lindenhof", item.GetProperty("customerName").GetString());
        Assert.Equal(shop.Technician.Id, item.GetProperty("technicianId").GetGuid());
        Assert.Equal("Jonas Weber", item.GetProperty("technicianName").GetString());
        Assert.Equal("high", item.GetProperty("priority").GetString());
        Assert.Equal("assigned", item.GetProperty("status").GetString());
        Assert.Equal("2026-03-20", item.GetProperty("dueDate").GetString());
        Assert.Equal(Shop.Now, item.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(1, page.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task An_order_without_a_technician_and_a_due_date_has_empty_fields()
    {
        var shop = await Shop.OpenAsync(fixture);
        await shop.SaveAsync(shop.Order());
        using var client = await shop.ManagerClientAsync();

        var page = await client.GetJsonAsync(shop.ListUrl);

        var item = Assert.Single(page.GetProperty("items").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("technicianId").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("technicianName").ValueKind);
        Assert.Equal(JsonValueKind.Null, item.GetProperty("dueDate").ValueKind);
    }

    [Fact]
    public async Task A_technician_gets_only_the_orders_assigned_to_them()
    {
        var shop = await Shop.OpenAsync(fixture);
        var other = await shop.AnotherTechnicianAsync();
        var mine = shop.OrderIn(WorkOrderStatus.Assigned);
        await shop.SaveAsync(mine, shop.OrderIn(WorkOrderStatus.Assigned, other), shop.Order());
        using var client = await shop.TechnicianClientAsync();

        var filtered = await client.GetJsonAsync(shop.ListUrl);
        var everything = await client.GetJsonAsync($"{Url}?pageSize=100");

        Assert.Equal([mine.Id], Ids(filtered));
        Assert.Equal([mine.Id], Ids(everything));
    }

    [Fact]
    public async Task A_manager_gets_the_orders_of_every_technician()
    {
        var shop = await Shop.OpenAsync(fixture);
        var other = await shop.AnotherTechnicianAsync();
        await shop.SaveAsync(
            shop.OrderIn(WorkOrderStatus.Assigned), shop.OrderIn(WorkOrderStatus.Assigned, other), shop.Order());
        using var client = await shop.ManagerClientAsync();

        var page = await client.GetJsonAsync(shop.ListUrl);

        Assert.Equal(3, page.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task The_technician_filter_gives_a_manager_the_orders_of_that_technician()
    {
        var shop = await Shop.OpenAsync(fixture);
        var other = await shop.AnotherTechnicianAsync();
        var theirs = shop.OrderIn(WorkOrderStatus.InProgress, other);
        await shop.SaveAsync(shop.OrderIn(WorkOrderStatus.Assigned), theirs, shop.Order());
        using var client = await shop.ManagerClientAsync();

        var page = await client.GetJsonAsync($"{shop.ListUrl}&technicianId={other.Id}");

        Assert.Equal([theirs.Id], Ids(page));
    }

    /// <summary>The filter works on top of the technician's own orders. It can't open someone else's.</summary>
    [Fact]
    public async Task The_technician_filter_gives_a_technician_nothing_for_someone_else()
    {
        var shop = await Shop.OpenAsync(fixture);
        var other = await shop.AnotherTechnicianAsync();
        var mine = shop.OrderIn(WorkOrderStatus.Assigned);
        await shop.SaveAsync(mine, shop.OrderIn(WorkOrderStatus.Assigned, other));
        using var client = await shop.TechnicianClientAsync();

        var someoneElse = await client.GetJsonAsync($"{shop.ListUrl}&technicianId={other.Id}");
        var myself = await client.GetJsonAsync($"{shop.ListUrl}&technicianId={shop.Technician.Id}");

        Assert.Empty(Ids(someoneElse));
        Assert.Equal(0, someoneElse.GetProperty("total").GetInt32());
        Assert.Equal([mine.Id], Ids(myself));
    }

    [Fact]
    public async Task The_status_filter_takes_several_statuses()
    {
        var shop = await Shop.OpenAsync(fixture);
        var fresh = shop.OrderIn(WorkOrderStatus.New);
        var waiting = shop.OrderIn(WorkOrderStatus.WaitingForParts);
        await shop.SaveAsync(fresh, waiting, shop.OrderIn(WorkOrderStatus.Assigned), shop.OrderIn(WorkOrderStatus.Closed));
        using var client = await shop.ManagerClientAsync();

        var one = await client.GetJsonAsync($"{shop.ListUrl}&status=waitingForParts");
        var two = await client.GetJsonAsync($"{shop.ListUrl}&status=new&status=waitingForParts&sort=number&direction=asc");

        Assert.Equal([waiting.Id], Ids(one));
        Assert.Equal([fresh.Id, waiting.Id], Ids(two));
    }

    [Fact]
    public async Task The_names_in_the_query_are_read_in_any_case()
    {
        var shop = await Shop.OpenAsync(fixture);
        var waiting = shop.OrderIn(WorkOrderStatus.WaitingForParts);
        await shop.SaveAsync(waiting, shop.Order());
        using var client = await shop.ManagerClientAsync();

        var page = await client.GetJsonAsync($"{shop.ListUrl}&status=WAITINGFORPARTS&priority=Normal&sort=DueDate&direction=ASC");

        Assert.Equal([waiting.Id], Ids(page));
    }

    [Fact]
    public async Task The_priority_filter_gives_the_orders_with_that_priority()
    {
        var shop = await Shop.OpenAsync(fixture);
        var urgent = shop.Order(priority: Priority.Urgent);
        await shop.SaveAsync(urgent, shop.Order(priority: Priority.Low), shop.Order(priority: Priority.High));
        using var client = await shop.ManagerClientAsync();

        var page = await client.GetJsonAsync($"{shop.ListUrl}&priority=urgent");

        Assert.Equal([urgent.Id], Ids(page));
    }

    [Fact]
    public async Task The_customer_filter_gives_the_orders_of_that_customer()
    {
        var shop = await Shop.OpenAsync(fixture);
        var otherCustomer = new Customer("Hotel Seeblick", "040 5550 177", null, null);
        var mine = shop.Order();
        await shop.SaveAsync(otherCustomer, mine, shop.Order(customer: otherCustomer));
        using var client = await shop.ManagerClientAsync();

        var page = await client.GetJsonAsync(shop.ListUrl);

        Assert.Equal([mine.Id], Ids(page));
    }

    [Fact]
    public async Task The_overdue_filter_gives_open_orders_with_a_due_date_before_today()
    {
        var shop = await Shop.OpenAsync(fixture);
        var today = shop.Today();
        var yesterday = today.AddDays(-1);
        var late = shop.OrderIn(WorkOrderStatus.InProgress, dueDate: yesterday);
        var lateAndNew = shop.Order(dueDate: yesterday);
        await shop.SaveAsync(
            late,
            lateAndNew,
            shop.Order(dueDate: today),
            shop.Order(dueDate: null),
            shop.OrderIn(WorkOrderStatus.Completed, dueDate: yesterday),
            shop.OrderIn(WorkOrderStatus.Closed, dueDate: yesterday),
            shop.OrderIn(WorkOrderStatus.Cancelled, dueDate: yesterday));
        using var client = await shop.ManagerClientAsync();

        var overdue = await client.GetJsonAsync($"{shop.ListUrl}&overdue=true&sort=number&direction=asc");
        var all = await client.GetJsonAsync($"{shop.ListUrl}&overdue=false");

        Assert.Equal([late.Id, lateAndNew.Id], Ids(overdue));
        Assert.Equal(7, all.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Every_item_says_if_the_order_is_overdue()
    {
        var shop = await Shop.OpenAsync(fixture);
        var today = shop.Today();
        var yesterday = today.AddDays(-1);
        WorkOrder[] orders =
        [
            shop.Order(dueDate: yesterday),
            shop.OrderIn(WorkOrderStatus.InProgress, dueDate: yesterday),
            shop.Order(dueDate: today),
            shop.Order(dueDate: null),
            shop.OrderIn(WorkOrderStatus.Completed, dueDate: yesterday),
            shop.OrderIn(WorkOrderStatus.Closed, dueDate: yesterday),
            shop.OrderIn(WorkOrderStatus.Cancelled, dueDate: yesterday),
        ];
        await shop.SaveAsync([.. orders]);
        using var client = await shop.ManagerClientAsync();

        var page = await client.GetJsonAsync($"{shop.ListUrl}&sort=number&direction=asc");

        var flags = page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("isOverdue").GetBoolean());
        Assert.Equal([true, true, false, false, false, false, false], flags);
        Assert.Equal(orders.Select(order => order.IsOverdue(today)), flags);
    }

    [Fact]
    public async Task Every_item_says_if_the_order_is_due_soon()
    {
        var shop = await Shop.OpenAsync(fixture);
        var today = shop.Today();
        var tomorrow = today.AddDays(1);
        WorkOrder[] orders =
        [
            shop.Order(dueDate: today.AddDays(-1)),
            shop.Order(dueDate: today),
            shop.OrderIn(WorkOrderStatus.WaitingForParts, dueDate: tomorrow),
            shop.Order(dueDate: today.AddDays(2)),
            shop.Order(dueDate: null),
            shop.OrderIn(WorkOrderStatus.Completed, dueDate: today),
            shop.OrderIn(WorkOrderStatus.Closed, dueDate: tomorrow),
            shop.OrderIn(WorkOrderStatus.Cancelled, dueDate: today),
        ];
        await shop.SaveAsync([.. orders]);
        using var client = await shop.ManagerClientAsync();

        var page = await client.GetJsonAsync($"{shop.ListUrl}&sort=number&direction=asc");

        var flags = page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("isDueSoon").GetBoolean());
        Assert.Equal([false, true, true, false, false, false, false, false], flags);
        Assert.Equal(orders.Select(order => order.IsDueSoon(today)), flags);
    }

    [Fact]
    public async Task The_list_says_which_day_it_is_at_the_company()
    {
        var shop = await Shop.OpenAsync(fixture);
        using var client = await shop.ManagerClientAsync();

        var page = await client.GetJsonAsync(shop.ListUrl);

        Assert.Equal(shop.Today().ToString("yyyy-MM-dd"), page.GetProperty("today").GetString());
    }

    /// <summary>
    /// 29 March 2026 is the day the clock goes forward in Berlin. The day runs from 23:00 UTC
    /// the evening before to 22:00 UTC, which is 23 hours. Start plus 24 hours would also take
    /// the order of 22:30 UTC, which belongs to 30 March.
    /// </summary>
    [Fact]
    public async Task The_created_filter_runs_from_local_midnight_to_the_next_local_midnight()
    {
        var shop = await Shop.OpenAsync(fixture);
        var first = shop.Order("First minute of the day", createdAt: Utc(2026, 3, 28, 23, 0));
        var last = shop.Order("Last minute of the day", createdAt: Utc(2026, 3, 29, 21, 59));
        await shop.SaveAsync(
            shop.Order("The evening before", createdAt: Utc(2026, 3, 28, 22, 59)),
            first,
            last,
            shop.Order("Midnight of the next day", createdAt: Utc(2026, 3, 29, 22, 0)),
            shop.Order("Half an hour into the next day", createdAt: Utc(2026, 3, 29, 22, 30)));
        using var client = await shop.ManagerClientAsync();

        var page = await client.GetJsonAsync(
            $"{shop.ListUrl}&createdFrom=2026-03-29&createdTo=2026-03-29&sort=createdAt&direction=asc");

        Assert.Equal([first.Id, last.Id], Ids(page));
    }

    /// <summary>25 October 2026 has 25 hours in Berlin. The order of 22:30 UTC still belongs to it.</summary>
    [Fact]
    public async Task The_created_filter_takes_the_whole_long_day_in_autumn()
    {
        var shop = await Shop.OpenAsync(fixture);
        var first = shop.Order(createdAt: Utc(2026, 10, 24, 22, 0));
        var last = shop.Order(createdAt: Utc(2026, 10, 25, 22, 30));
        await shop.SaveAsync(
            shop.Order(createdAt: Utc(2026, 10, 24, 21, 59)), first, last, shop.Order(createdAt: Utc(2026, 10, 25, 23, 0)));
        using var client = await shop.ManagerClientAsync();

        var page = await client.GetJsonAsync(
            $"{shop.ListUrl}&createdFrom=2026-10-25&createdTo=2026-10-25&sort=createdAt&direction=asc");

        Assert.Equal([first.Id, last.Id], Ids(page));
    }

    [Fact]
    public async Task The_created_filter_includes_both_days_and_works_with_one_end_only()
    {
        var shop = await Shop.OpenAsync(fixture);
        var monday = shop.Order(createdAt: Utc(2026, 6, 1, 10, 0));
        var tuesday = shop.Order(createdAt: Utc(2026, 6, 2, 10, 0));
        var wednesday = shop.Order(createdAt: Utc(2026, 6, 3, 10, 0));
        var thursday = shop.Order(createdAt: Utc(2026, 6, 4, 10, 0));
        await shop.SaveAsync(monday, tuesday, wednesday, thursday);
        using var client = await shop.ManagerClientAsync();
        const string sorted = "sort=createdAt&direction=asc";

        var both = await client.GetJsonAsync($"{shop.ListUrl}&createdFrom=2026-06-02&createdTo=2026-06-03&{sorted}");
        var from = await client.GetJsonAsync($"{shop.ListUrl}&createdFrom=2026-06-03&{sorted}");
        var to = await client.GetJsonAsync($"{shop.ListUrl}&createdTo=2026-06-02&{sorted}");

        Assert.Equal([tuesday.Id, wednesday.Id], Ids(both));
        Assert.Equal([wednesday.Id, thursday.Id], Ids(from));
        Assert.Equal([monday.Id, tuesday.Id], Ids(to));
    }

    [Fact]
    public async Task The_completed_filter_uses_the_completed_time_in_the_company_time_zone()
    {
        var shop = await Shop.OpenAsync(fixture);
        var first = shop.OrderIn(WorkOrderStatus.Completed, completedAt: Utc(2026, 3, 28, 23, 0));
        var last = shop.OrderIn(WorkOrderStatus.Closed, completedAt: Utc(2026, 3, 29, 21, 59));
        await shop.SaveAsync(
            shop.OrderIn(WorkOrderStatus.Completed, completedAt: Utc(2026, 3, 28, 22, 59)),
            first,
            last,
            shop.OrderIn(WorkOrderStatus.Completed, completedAt: Utc(2026, 3, 29, 22, 30)),
            shop.OrderIn(WorkOrderStatus.InProgress));
        using var client = await shop.ManagerClientAsync();

        var page = await client.GetJsonAsync(
            $"{shop.ListUrl}&completedFrom=2026-03-29&completedTo=2026-03-29&sort=number&direction=asc");

        Assert.Equal([first.Id, last.Id], Ids(page));
    }

    [Fact]
    public async Task The_due_filter_includes_both_days_and_works_with_one_end_only()
    {
        var shop = await Shop.OpenAsync(fixture);
        var monday = shop.Order(dueDate: new DateOnly(2026, 6, 1));
        var tuesday = shop.Order(dueDate: new DateOnly(2026, 6, 2));
        var wednesday = shop.Order(dueDate: new DateOnly(2026, 6, 3));
        var thursday = shop.Order(dueDate: new DateOnly(2026, 6, 4));
        await shop.SaveAsync(monday, tuesday, wednesday, thursday);
        using var client = await shop.ManagerClientAsync();
        const string sorted = "sort=dueDate&direction=asc";

        var both = await client.GetJsonAsync($"{shop.ListUrl}&dueFrom=2026-06-02&dueTo=2026-06-03&{sorted}");
        var oneDay = await client.GetJsonAsync($"{shop.ListUrl}&dueFrom=2026-06-02&dueTo=2026-06-02&{sorted}");
        var from = await client.GetJsonAsync($"{shop.ListUrl}&dueFrom=2026-06-03&{sorted}");
        var to = await client.GetJsonAsync($"{shop.ListUrl}&dueTo=2026-06-02&{sorted}");

        Assert.Equal([tuesday.Id, wednesday.Id], Ids(both));
        Assert.Equal([tuesday.Id], Ids(oneDay));
        Assert.Equal([wednesday.Id, thursday.Id], Ids(from));
        Assert.Equal([monday.Id, tuesday.Id], Ids(to));
    }

    [Theory]
    [InlineData("dueFrom=2026-06-01")]
    [InlineData("dueTo=2026-06-30")]
    [InlineData("dueFrom=2026-06-01&dueTo=2026-06-30")]
    public async Task The_due_filter_leaves_out_orders_without_a_due_date(string filter)
    {
        var shop = await Shop.OpenAsync(fixture);
        var due = shop.Order(dueDate: new DateOnly(2026, 6, 15));
        await shop.SaveAsync(due, shop.Order(dueDate: null));
        using var client = await shop.ManagerClientAsync();

        var page = await client.GetJsonAsync($"{shop.ListUrl}&{filter}");

        Assert.Equal([due.Id], Ids(page));
    }

    /// <summary>The filter asks only for the day. Open or not is the job of the status filter.</summary>
    [Fact]
    public async Task The_due_filter_takes_every_status_and_works_with_the_status_filter()
    {
        var shop = await Shop.OpenAsync(fixture);
        var day = new DateOnly(2026, 6, 2);
        var started = shop.OrderIn(WorkOrderStatus.InProgress, dueDate: day);
        var completed = shop.OrderIn(WorkOrderStatus.Completed, dueDate: day);
        var cancelled = shop.OrderIn(WorkOrderStatus.Cancelled, dueDate: day);
        await shop.SaveAsync(
            started, completed, cancelled, shop.OrderIn(WorkOrderStatus.InProgress, dueDate: day.AddDays(1)));
        using var client = await shop.ManagerClientAsync();
        const string filter = "dueFrom=2026-06-02&dueTo=2026-06-02&sort=number&direction=asc";

        var everyStatus = await client.GetJsonAsync($"{shop.ListUrl}&{filter}");
        var oneStatus = await client.GetJsonAsync($"{shop.ListUrl}&{filter}&status=inProgress");

        Assert.Equal([started.Id, completed.Id, cancelled.Id], Ids(everyStatus));
        Assert.Equal([started.Id], Ids(oneStatus));
    }

    [Fact]
    public async Task The_due_filter_gives_a_technician_only_their_own_orders()
    {
        var shop = await Shop.OpenAsync(fixture);
        var other = await shop.AnotherTechnicianAsync();
        var day = new DateOnly(2026, 6, 2);
        var mine = shop.OrderIn(WorkOrderStatus.Assigned, dueDate: day);
        await shop.SaveAsync(
            mine,
            shop.OrderIn(WorkOrderStatus.Assigned, dueDate: day.AddDays(1)),
            shop.OrderIn(WorkOrderStatus.Assigned, other, dueDate: day));
        using var client = await shop.TechnicianClientAsync();

        var page = await client.GetJsonAsync($"{Url}?dueFrom=2026-06-02&dueTo=2026-06-02&pageSize=100");

        Assert.Equal([mine.Id], Ids(page));
    }

    [Fact]
    public async Task Search_finds_text_in_the_title_in_any_case()
    {
        var shop = await Shop.OpenAsync(fixture);
        var token = TestDatabase.NewToken();
        var match = shop.Order($"Oven {token} does not heat");
        await shop.SaveAsync(match, shop.Order("Dishwasher leaks"));
        using var client = await shop.ManagerClientAsync();

        var page = await client.GetJsonAsync($"{Url}?search={token.ToUpperInvariant()}");

        Assert.Equal([match.Id], Ids(page));
    }

    [Fact]
    public async Task Search_finds_text_in_the_customer_name()
    {
        var token = TestDatabase.NewToken();
        var shop = await Shop.OpenAsync(fixture, $"Bakery {token}");
        var otherCustomer = new Customer("Hotel Seeblick", "040 5550 177", null, null);
        var match = shop.Order();
        await shop.SaveAsync(otherCustomer, match, shop.Order(customer: otherCustomer));
        using var client = await shop.ManagerClientAsync();

        var page = await client.GetJsonAsync($"{Url}?search={token}");

        Assert.Equal([match.Id], Ids(page));
    }

    [Theory]
    [InlineData("WO-{0:D6}")]
    [InlineData("wo-{0:D6}")]
    [InlineData("{0:D6}")]
    public async Task Search_finds_the_order_number_as_it_is_shown(string format)
    {
        var shop = await Shop.OpenAsync(fixture);
        var match = shop.Order();
        await shop.SaveAsync(match, shop.Order());
        using var client = await shop.ManagerClientAsync();

        var page = await client.GetJsonAsync($"{shop.ListUrl}&search={string.Format(format, match.Number)}");

        Assert.Equal([match.Id], Ids(page));
    }

    [Fact]
    public async Task Search_gives_a_technician_only_their_own_orders()
    {
        var shop = await Shop.OpenAsync(fixture);
        var other = await shop.AnotherTechnicianAsync();
        var theirs = shop.OrderIn(WorkOrderStatus.Assigned, other);
        await shop.SaveAsync(theirs);
        using var client = await shop.TechnicianClientAsync();

        var page = await client.GetJsonAsync($"{Url}?search=WO-{theirs.Number:D6}");

        Assert.Empty(Ids(page));
    }

    /// <summary>"%" and "_" stand for any text in a SQL pattern. In the search they are plain characters.</summary>
    [Theory]
    [InlineData("%")]
    [InlineData("_")]
    public async Task Search_takes_pattern_characters_as_plain_text(string character)
    {
        var shop = await Shop.OpenAsync(fixture);
        var token = TestDatabase.NewToken();
        var match = shop.Order($"{token}{character}");
        await shop.SaveAsync(match, shop.Order($"{token}x"));
        using var client = await shop.ManagerClientAsync();

        var page = await client.GetJsonAsync($"{Url}?search={Uri.EscapeDataString(token + character)}");

        Assert.Equal([match.Id], Ids(page));
    }

    [Fact]
    public async Task The_newest_number_comes_first_when_no_sort_is_given()
    {
        var shop = await Shop.OpenAsync(fixture);
        var orders = new[] { shop.Order(), shop.Order(), shop.Order() };
        await shop.SaveAsync([.. orders]);
        using var client = await shop.ManagerClientAsync();

        var standard = await client.GetJsonAsync(shop.ListUrl);
        var ascending = await client.GetJsonAsync($"{shop.ListUrl}&sort=number&direction=asc");

        var byNumber = orders.OrderBy(order => order.Number).Select(order => order.Id).ToList();
        Assert.Equal(byNumber, Ids(ascending));
        Assert.Equal(byNumber.AsEnumerable().Reverse(), Ids(standard));
    }

    /// <summary>The priority is stored as text. Sorting that text would give High, Low, Normal, Urgent.</summary>
    [Fact]
    public async Task Sorting_by_priority_goes_from_low_to_urgent()
    {
        var shop = await Shop.OpenAsync(fixture);
        var high = shop.Order(priority: Priority.High);
        var low = shop.Order(priority: Priority.Low);
        var urgent = shop.Order(priority: Priority.Urgent);
        var normal = shop.Order(priority: Priority.Normal);
        await shop.SaveAsync(high, low, urgent, normal);
        using var client = await shop.ManagerClientAsync();

        var ascending = await client.GetJsonAsync($"{shop.ListUrl}&sort=priority&direction=asc");
        var descending = await client.GetJsonAsync($"{shop.ListUrl}&sort=priority&direction=desc");

        Assert.Equal([low.Id, normal.Id, high.Id, urgent.Id], Ids(ascending));
        Assert.Equal([urgent.Id, high.Id, normal.Id, low.Id], Ids(descending));
    }

    [Fact]
    public async Task Sorting_by_due_date_puts_orders_without_one_last_in_both_directions()
    {
        var shop = await Shop.OpenAsync(fixture);
        var none = shop.Order(dueDate: null);
        var later = shop.Order(dueDate: new DateOnly(2026, 5, 2));
        var sooner = shop.Order(dueDate: new DateOnly(2026, 5, 1));
        var noneAgain = shop.Order(dueDate: null);
        await shop.SaveAsync(none, later, sooner, noneAgain);
        using var client = await shop.ManagerClientAsync();

        var ascending = await client.GetJsonAsync($"{shop.ListUrl}&sort=dueDate&direction=asc");
        var descending = await client.GetJsonAsync($"{shop.ListUrl}&sort=dueDate&direction=desc");

        var withoutDate = new[] { none, noneAgain }.OrderBy(order => order.Number).Select(order => order.Id).ToList();
        Assert.Equal([sooner.Id, later.Id, .. withoutDate], Ids(ascending));
        Assert.Equal([later.Id, sooner.Id, .. withoutDate.AsEnumerable().Reverse()], Ids(descending));
    }

    [Fact]
    public async Task Sorting_by_created_date_works_in_both_directions()
    {
        var shop = await Shop.OpenAsync(fixture);
        var second = shop.Order(createdAt: Utc(2026, 6, 2, 10, 0));
        var third = shop.Order(createdAt: Utc(2026, 6, 3, 10, 0));
        var first = shop.Order(createdAt: Utc(2026, 6, 1, 10, 0));
        await shop.SaveAsync(second, third, first);
        using var client = await shop.ManagerClientAsync();

        var ascending = await client.GetJsonAsync($"{shop.ListUrl}&sort=createdAt&direction=asc");
        var descending = await client.GetJsonAsync($"{shop.ListUrl}&sort=createdAt&direction=desc");

        Assert.Equal([first.Id, second.Id, third.Id], Ids(ascending));
        Assert.Equal([third.Id, second.Id, first.Id], Ids(descending));
    }

    /// <summary>
    /// Six orders with the same priority, due date and created time, read one per page.
    /// Without a second sort on the number, the database may give them in another order on each page,
    /// and an order shows twice or not at all.
    /// </summary>
    [Theory]
    [InlineData("priority", "asc")]
    [InlineData("priority", "desc")]
    [InlineData("dueDate", "asc")]
    [InlineData("dueDate", "desc")]
    [InlineData("createdAt", "asc")]
    [InlineData("createdAt", "desc")]
    public async Task Orders_with_the_same_sort_value_are_sorted_by_number(string sort, string direction)
    {
        var shop = await Shop.OpenAsync(fixture);
        var orders = Enumerable.Range(0, 6).Select(_ => shop.Order(dueDate: new DateOnly(2026, 5, 1))).ToArray();
        await shop.SaveAsync([.. orders]);
        using var client = await shop.ManagerClientAsync();

        var ids = new List<Guid>();
        for (var page = 1; page <= orders.Length; page++)
        {
            var result = await client.GetJsonAsync(
                $"{shop.ListUrl}&sort={sort}&direction={direction}&pageSize=1&page={page}");
            ids.AddRange(Ids(result));
        }

        var byNumber = orders.OrderBy(order => order.Number).Select(order => order.Id);
        Assert.Equal(direction == "asc" ? byNumber : byNumber.Reverse(), ids);
    }

    [Fact]
    public async Task The_list_comes_in_pages_of_25_unless_asked_otherwise()
    {
        var shop = await Shop.OpenAsync(fixture);
        await shop.SaveAsync([.. Enumerable.Range(0, 27).Select(_ => shop.Order())]);
        using var client = await shop.ManagerClientAsync();

        var first = await client.GetJsonAsync(shop.ListUrl);
        var second = await client.GetJsonAsync($"{shop.ListUrl}&page=2");
        var small = await client.GetJsonAsync($"{shop.ListUrl}&pageSize=10&page=3");

        Assert.Equal(25, first.GetProperty("items").GetArrayLength());
        Assert.Equal(25, first.GetProperty("pageSize").GetInt32());
        Assert.Equal(27, first.GetProperty("total").GetInt32());
        Assert.Equal(2, second.GetProperty("items").GetArrayLength());
        Assert.Equal(7, small.GetProperty("items").GetArrayLength());
        Assert.Equal(27, small.GetProperty("total").GetInt32());
    }

    [Theory]
    [InlineData("page", "page=0")]
    [InlineData("pageSize", "pageSize=101")]
    [InlineData("pageSize", "pageSize=0")]
    [InlineData("status", "status=new&status=broken")]
    [InlineData("status", "status=3")]
    [InlineData("priority", "priority=soon")]
    [InlineData("priority", "priority=1")]
    [InlineData("sort", "sort=title")]
    [InlineData("direction", "direction=up")]
    [InlineData("createdFrom", "createdFrom=0001-01-01")]
    [InlineData("createdTo", "createdTo=9999-12-31")]
    [InlineData("completedFrom", "completedFrom=0001-01-01")]
    [InlineData("completedTo", "completedTo=9999-12-31")]
    [InlineData("dueFrom", "dueFrom=0001-01-01")]
    [InlineData("dueTo", "dueTo=9999-12-31")]
    public async Task Returns_400_and_names_the_field(string field, string query)
    {
        var manager = await TestLogin.CreateAsync(fixture, Role.Manager);
        using var client = await fixture.CreateClientAsync(manager);

        using var response = await client.GetAsync($"{Url}?{query}", Cancellation);

        await CustomerTests.AssertFieldErrorAsync(response, field);
    }

    [Fact]
    public async Task Returns_400_for_a_search_text_that_is_too_long()
    {
        var manager = await TestLogin.CreateAsync(fixture, Role.Manager);
        using var client = await fixture.CreateClientAsync(manager);

        using var response = await client.GetAsync($"{Url}?search={new string('a', Limits.SearchMax + 1)}", Cancellation);

        await CustomerTests.AssertFieldErrorAsync(response, "search");
    }

    [Theory]
    [InlineData("technicianId=abc")]
    [InlineData("customerId=7")]
    [InlineData("createdFrom=yesterday")]
    [InlineData("dueFrom=yesterday")]
    [InlineData("overdue=maybe")]
    [InlineData("page=two")]
    public async Task Returns_400_for_a_value_that_can_not_be_read(string query)
    {
        var manager = await TestLogin.CreateAsync(fixture, Role.Manager);
        using var client = await fixture.CreateClientAsync(manager);

        using var response = await client.GetAsync($"{Url}?{query}", Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("request.invalid", await response.ReadCodeAsync());
    }

    private static DateTimeOffset Utc(int year, int month, int day, int hour, int minute) =>
        new(year, month, day, hour, minute, 0, TimeSpan.Zero);

    private static IEnumerable<Guid> Ids(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid());
}
