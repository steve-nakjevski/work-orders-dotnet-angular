using System.Net;
using ClosedXML.Excel;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Api.Tests.Time;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.WorkOrders;

public sealed class WorkOrderExportTests(ApiFixture fixture)
{
    private const string Url = "/api/work-orders/export";

    private const int Number = 1;
    private const int Title = 2;
    private const int CustomerName = 3;
    private const int Technician = 4;
    private const int Priority = 5;
    private const int Status = 6;
    private const int DueDate = 7;
    private const int Created = 8;
    private const int Completed = 9;
    private const int Labour = 10;
    private const int Parts = 11;
    private const int Total = 12;

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Without_a_login_it_returns_401()
    {
        using var client = fixture.CreateClient();

        using var response = await client.GetAsync(Url, Cancellation);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task A_technician_gets_403()
    {
        var shop = await Shop.OpenAsync(fixture);
        using var client = await shop.TechnicianClientAsync();

        using var response = await client.GetAsync(Url, Cancellation);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("auth.forbidden", await response.ReadCodeAsync());
    }

    [Fact]
    public async Task A_filter_value_that_is_not_a_choice_returns_400()
    {
        var shop = await Shop.OpenAsync(fixture);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.GetAsync($"{Url}?priority=soon", Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.ReadErrorsAsync()).TryGetProperty("priority", out _));
    }

    [Fact]
    public async Task The_answer_is_an_Excel_file_named_after_the_day()
    {
        var shop = await Shop.OpenAsync(fixture);
        using var client = await shop.ManagerClientAsync();

        using var response = await client.GetAsync(Export(shop), Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal($"work-orders-{shop.Today():yyyy-MM-dd}.xlsx", FileName(response));
    }

    /// <summary>At 00:30 on 1 April at the company it is still 31 March in UTC.</summary>
    [Fact]
    public async Task The_day_in_the_file_name_is_the_day_at_the_company()
    {
        await using var api = await ApiAtFixedTime.StartAsync(
            fixture, "export_day", new DateTimeOffset(2026, 3, 31, 22, 30, 0, TimeSpan.Zero));
        using var client = await api.CreateClientAsync(await api.CreateLoginAsync(Role.Manager, "Maria Keller"));

        using var response = await client.GetAsync(Url, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("work-orders-2026-04-01.xlsx", FileName(response));
    }

    [Fact]
    public async Task The_rows_are_the_filtered_list_in_the_same_order_on_all_pages()
    {
        var shop = await Shop.OpenAsync(fixture);
        var other = await Shop.OpenAsync(fixture);
        await shop.SaveAsync(
            shop.Order(priority: Domain.Priority.High, dueDate: new DateOnly(2026, 5, 20)),
            shop.Order(priority: Domain.Priority.Low, dueDate: new DateOnly(2026, 5, 1)),
            shop.Order(priority: Domain.Priority.High),
            shop.Order(priority: Domain.Priority.High, dueDate: new DateOnly(2026, 5, 3)),
            shop.Order(priority: Domain.Priority.High, dueDate: new DateOnly(2026, 5, 3)),
            other.Order(priority: Domain.Priority.High, dueDate: new DateOnly(2026, 5, 2)));
        using var client = await shop.ManagerClientAsync();
        const string filter = "&priority=high&sort=dueDate&direction=asc";

        var list = await client.GetJsonAsync(shop.ListUrl + filter + "&pageSize=100");
        using var book = await ExportAsync(client, Export(shop) + filter + "&page=2&pageSize=1");

        var listed = list.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("number").GetString())
            .ToArray();
        Assert.Equal(4, listed.Length);
        Assert.Equal(listed, Rows(book).Select(row => row.Cell(Number).GetString()));
    }

    [Fact]
    public async Task The_due_filter_gives_the_orders_due_from_the_first_to_the_last_day()
    {
        var shop = await Shop.OpenAsync(fixture);
        var first = shop.Order(dueDate: new DateOnly(2026, 5, 2));
        var last = shop.Order(dueDate: new DateOnly(2026, 5, 3));
        await shop.SaveAsync(
            shop.Order(dueDate: new DateOnly(2026, 5, 1)),
            first,
            last,
            shop.Order(dueDate: new DateOnly(2026, 5, 4)),
            shop.Order(dueDate: null));
        using var client = await shop.ManagerClientAsync();

        using var book = await ExportAsync(
            client, Export(shop) + "&dueFrom=2026-05-02&dueTo=2026-05-03&sort=dueDate&direction=asc");

        Assert.Equal(
            new[] { first, last }.Select(order => $"WO-{order.Number:D6}"),
            Rows(book).Select(row => row.Cell(Number).GetString()));
    }

    [Fact]
    public async Task Without_matching_orders_the_file_has_only_the_header_row()
    {
        var shop = await Shop.OpenAsync(fixture);
        using var client = await shop.ManagerClientAsync();

        using var book = await ExportAsync(client, Export(shop));

        var sheet = book.Worksheet(1);
        Assert.Equal(1, sheet.LastRowUsed()?.RowNumber());
        Assert.Equal("Number", sheet.Cell(1, Number).GetString());
    }

    [Fact]
    public async Task The_header_row_is_bold_and_frozen_and_has_a_filter()
    {
        var shop = await Shop.OpenAsync(fixture);
        await shop.SaveAsync(shop.Order());
        using var client = await shop.ManagerClientAsync();

        using var book = await ExportAsync(client, Export(shop));

        var sheet = book.Worksheet(1);
        Assert.Equal(
            [
                "Number", "Title", "Customer", "Technician", "Priority", "Status", "Due date", "Created",
                "Completed", "Labour (EUR)", "Parts (EUR)", "Total (EUR)",
            ],
            sheet.Row(1).CellsUsed().Select(cell => cell.GetString()));
        Assert.All(sheet.Row(1).CellsUsed(), cell => Assert.True(cell.Style.Font.Bold));
        Assert.False(sheet.Cell(2, Number).Style.Font.Bold);
        Assert.Equal(1, sheet.SheetView.SplitRow);
        Assert.True(sheet.AutoFilter.IsEnabled);
        Assert.Equal("A1:L2", sheet.AutoFilter.Range.RangeAddress.ToString());
    }

    [Fact]
    public async Task Names_are_written_as_the_app_shows_them()
    {
        var shop = await Shop.OpenAsync(fixture);
        await shop.SaveAsync(shop.OrderIn(WorkOrderStatus.WaitingForParts), shop.Order(priority: Domain.Priority.Urgent));
        using var client = await shop.ManagerClientAsync();

        using var book = await ExportAsync(client, Export(shop) + "&sort=number&direction=asc");

        var rows = Rows(book);
        Assert.StartsWith("WO-", rows[0].Cell(Number).GetString());
        Assert.Equal("Coffee machine shows error 8", rows[0].Cell(Title).GetString());
        Assert.Equal("Cafe Lindenhof", rows[0].Cell(CustomerName).GetString());
        Assert.Equal("Jonas Weber", rows[0].Cell(Technician).GetString());
        Assert.Equal("Normal", rows[0].Cell(Priority).GetString());
        Assert.Equal("Waiting for parts", rows[0].Cell(Status).GetString());
        Assert.True(rows[1].Cell(Technician).IsEmpty());
        Assert.Equal("Urgent", rows[1].Cell(Priority).GetString());
        Assert.Equal("New", rows[1].Cell(Status).GetString());
    }

    /// <summary>22:30 UTC on 1 July is 00:30 on 2 July at the company.</summary>
    [Fact]
    public async Task Dates_are_real_dates_in_company_time()
    {
        var shop = await Shop.OpenAsync(fixture);
        var lateEvening = new DateTimeOffset(2026, 7, 1, 22, 30, 0, TimeSpan.Zero);
        var order = shop.Order(dueDate: new DateOnly(2026, 7, 15), createdAt: lateEvening);
        Shop.Must(order.Assign(shop.Technician.User, shop.Manager.User, lateEvening));
        Shop.Must(order.ChangeStatus(StatusAction.Start, null, shop.Technician.User, lateEvening));
        Shop.Must(order.AddLine(LineKind.Labour, "Replaced the pump", 1m, 48m, shop.Technician.User));
        Shop.Must(order.ChangeStatus(StatusAction.Complete, null, shop.Technician.User, lateEvening.AddHours(1)));
        await shop.SaveAsync(order, shop.Order());
        using var client = await shop.ManagerClientAsync();

        using var book = await ExportAsync(client, Export(shop) + "&sort=number&direction=asc");

        var row = Rows(book)[0];
        Assert.Equal(XLDataType.DateTime, row.Cell(DueDate).DataType);
        Assert.Equal(new DateTime(2026, 7, 15), row.Cell(DueDate).GetDateTime());
        Assert.Equal("yyyy-mm-dd", row.Cell(DueDate).Style.DateFormat.Format);
        Assert.Equal(XLDataType.DateTime, row.Cell(Created).DataType);
        Assert.Equal(new DateTime(2026, 7, 2, 0, 30, 0), row.Cell(Created).GetDateTime());
        Assert.Equal("yyyy-mm-dd hh:mm", row.Cell(Created).Style.DateFormat.Format);
        Assert.Equal(XLDataType.DateTime, row.Cell(Completed).DataType);
        Assert.Equal(new DateTime(2026, 7, 2, 1, 30, 0), row.Cell(Completed).GetDateTime());

        var open = Rows(book)[1];
        Assert.True(open.Cell(DueDate).IsEmpty());
        Assert.True(open.Cell(Completed).IsEmpty());
    }

    /// <summary>
    /// 1.5 x 0.33 is 0.495, which is 0.50 on the line. Two such lines are 1.00.
    /// Adding first and rounding after would give 0.99.
    /// </summary>
    [Fact]
    public async Task Amounts_are_numbers_and_equal_the_totals_of_the_details()
    {
        var shop = await Shop.OpenAsync(fixture);
        var order = shop.OrderIn(WorkOrderStatus.InProgress);
        var technician = shop.Technician.User;
        Shop.Must(order.AddLine(LineKind.Labour, "Checked the pump", 1.5m, 0.33m, technician));
        Shop.Must(order.AddLine(LineKind.Labour, "Cleaned the valve", 1.5m, 0.33m, technician));
        Shop.Must(order.AddLine(LineKind.Part, "Seal", 1.5m, 0.33m, technician));
        Shop.Must(order.AddLine(LineKind.Part, "Hose", 2m, 12.49m, technician));
        await shop.SaveAsync(order);
        using var client = await shop.ManagerClientAsync();

        var details = await client.GetJsonAsync(Orders.UrlOf(order.Id));
        using var book = await ExportAsync(client, Export(shop));

        var row = Rows(book).Single();
        Assert.All(
            new[] { Labour, Parts, Total },
            column =>
            {
                Assert.Equal(XLDataType.Number, row.Cell(column).DataType);
                Assert.Equal("#,##0.00", row.Cell(column).Style.NumberFormat.Format);
            });
        Assert.Equal(1.00m, Amount(row.Cell(Labour)));
        Assert.Equal(25.48m, Amount(row.Cell(Parts)));
        Assert.Equal(26.48m, Amount(row.Cell(Total)));
        Assert.Equal(details.GetProperty("labourTotal").GetDecimal(), Amount(row.Cell(Labour)));
        Assert.Equal(details.GetProperty("partsTotal").GetDecimal(), Amount(row.Cell(Parts)));
        Assert.Equal(details.GetProperty("total").GetDecimal(), Amount(row.Cell(Total)));
    }

    /// <summary>Excel runs a cell as a formula when it starts with one of these signs, unless the cell is text.</summary>
    [Theory]
    [InlineData("=1+1")]
    [InlineData("+49 30 5550 142")]
    [InlineData("-1+2")]
    [InlineData("@SUM(A1:A2)")]
    [InlineData("=HYPERLINK(\"https://example.com\",\"Click\")")]
    public async Task Text_that_looks_like_a_formula_stays_text(string text)
    {
        var shop = await Shop.OpenAsync(fixture, customerName: text);
        await shop.SaveAsync(shop.Order(title: text));
        using var client = await shop.ManagerClientAsync();

        using var book = await ExportAsync(client, Export(shop));

        var row = Rows(book).Single();
        Assert.All(
            new[] { CustomerName, Title },
            column =>
            {
                Assert.False(row.Cell(column).HasFormula);
                Assert.Equal(XLDataType.Text, row.Cell(column).DataType);
                Assert.Equal(text, row.Cell(column).GetString());
            });
    }

    [Fact]
    public async Task A_name_that_starts_with_an_apostrophe_keeps_it()
    {
        var shop = await Shop.OpenAsync(fixture, customerName: "'t Hoekje");
        await shop.SaveAsync(shop.Order(title: "'=1+1"));
        using var client = await shop.ManagerClientAsync();

        using var book = await ExportAsync(client, Export(shop));

        var row = Rows(book).Single();
        Assert.Equal("'t Hoekje", row.Cell(CustomerName).GetString());
        Assert.Equal("'=1+1", row.Cell(Title).GetString());
        Assert.False(row.Cell(Title).HasFormula);
    }

    /// <summary>A file can't hold U+0001. The sign is left out, and the other orders are still there.</summary>
    [Fact]
    public async Task A_title_with_a_control_character_does_not_break_the_export()
    {
        var shop = await Shop.OpenAsync(fixture);
        await shop.SaveAsync(shop.Order(title: "Pump\u0001 leaks\u000B again"), shop.Order(title: "Door seal is loose"));
        using var client = await shop.ManagerClientAsync();

        using var book = await ExportAsync(client, Export(shop) + "&sort=number&direction=asc");

        Assert.Equal(
            ["Pump leaks again", "Door seal is loose"],
            Rows(book).Select(row => row.Cell(Title).GetString()));
    }

    /// <summary>U+FFFE and U+FFFF are no characters, and the file format refuses them like the control characters.</summary>
    [Fact]
    public async Task A_title_with_U_FFFE_or_U_FFFF_does_not_break_the_export()
    {
        var shop = await Shop.OpenAsync(fixture);
        await shop.SaveAsync(shop.Order(title: "Pump\uFFFE leaks\uFFFF again"), shop.Order(title: "Door seal is loose"));
        using var client = await shop.ManagerClientAsync();

        using var book = await ExportAsync(client, Export(shop) + "&sort=number&direction=asc");

        Assert.Equal(
            ["Pump leaks again", "Door seal is loose"],
            Rows(book).Select(row => row.Cell(Title).GetString()));
    }

    /// <summary>The orders are counted before any of them is loaded, so the answer for too many is quick.</summary>
    [Fact]
    public async Task At_10000_orders_it_exports_and_at_10001_it_returns_400()
    {
        await using var api = await ApiAtFixedTime.StartAsync(fixture, "export_limit", Shop.Now);
        var manager = await api.CreateLoginAsync(Role.Manager, "Maria Keller");
        var customer = new Customer("Cafe Lindenhof", "030 5550 142", "office@lindenhof.example.com", "Lindenweg 4, Berlin");
        await api.SaveAsync(customer);
        var shop = new Shop(fixture, manager, manager, customer);
        await api.SaveTogetherAsync([.. Enumerable.Range(0, Limits.ExportMaxRows).Select(_ => shop.Order())]);
        using var client = await api.CreateClientAsync(manager);

        using (var book = await ExportAsync(client, Url))
        {
            Assert.Equal(Limits.ExportMaxRows + 1, book.Worksheet(1).LastRowUsed()?.RowNumber());
        }

        await api.SaveAsync(shop.Order());
        using var response = await client.GetAsync(Url, Cancellation);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.ReadJsonAsync();
        Assert.Equal("request.invalid", problem.GetProperty("code").GetString());
        Assert.Equal(
            "The export has more than 10,000 orders. Narrow the filters and try again.",
            problem.GetProperty("detail").GetString());

        using var narrowed = await client.GetAsync($"{Url}?search=nothing-has-this-title", Cancellation);
        Assert.Equal(HttpStatusCode.OK, narrowed.StatusCode);
    }

    private static string Export(Shop shop) => $"{Url}?customerId={shop.Customer.Id}";

    private static string? FileName(HttpResponseMessage response) =>
        response.Content.Headers.ContentDisposition?.FileName?.Trim('"');

    private static async Task<XLWorkbook> ExportAsync(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url, Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var file = new MemoryStream(await response.Content.ReadAsByteArrayAsync(Cancellation));
        return new XLWorkbook(file);
    }

    /// <summary>Excel keeps a number as a double. Two decimals of it are the amount.</summary>
    private static decimal Amount(IXLCell cell) => Math.Round((decimal)cell.GetDouble(), 2);

    /// <summary>The rows under the header.</summary>
    private static List<IXLRow> Rows(XLWorkbook book) =>
        [.. book.Worksheet(1).RowsUsed().Where(row => row.RowNumber() > 1)];
}
