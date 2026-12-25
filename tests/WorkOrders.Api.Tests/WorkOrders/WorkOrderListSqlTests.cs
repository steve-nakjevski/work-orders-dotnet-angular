using System.Collections.Concurrent;
using System.Data.Common;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Infrastructure.Persistence;

namespace WorkOrders.Api.Tests.WorkOrders;

/// <summary>
/// The names are joined to the rows of the page. A join promises no order, so the sort has to be there
/// again on the outside. The rows can come back in the right order without it, so this looks at the SQL.
/// </summary>
public sealed class WorkOrderListSqlTests(ApiFixture fixture)
{
    private const string PriorityRank =
        "CASE WHEN w.priority = 'Low' THEN 0 WHEN w.priority = 'Normal' THEN 1 WHEN w.priority = 'High' THEN 2 ELSE 3 END";

    // "computed" are the values the page works out for its sort. The outside uses them by name.
    [Theory]
    [InlineData("", "0 AS c",
        "(SELECT 1), w.number DESC",
        "w0.c, w0.number DESC")]
    [InlineData("sort=number&direction=asc", "0 AS c",
        "(SELECT 1), w.number",
        "w0.c, w0.number")]
    [InlineData("sort=dueDate&direction=asc", "w.due_date IS NULL AS c",
        "w.due_date IS NULL, w.due_date, w.number",
        "w0.c, w0.due_date, w0.number")]
    [InlineData("sort=dueDate&direction=desc", "w.due_date IS NULL AS c",
        "w.due_date IS NULL, w.due_date DESC, w.number DESC",
        "w0.c, w0.due_date DESC, w0.number DESC")]
    [InlineData("sort=createdAt&direction=asc", "0 AS c",
        "(SELECT 1), w.created_at, w.number",
        "w0.c, w0.created_at, w0.number")]
    [InlineData("sort=createdAt&direction=desc", "0 AS c",
        "(SELECT 1), w.created_at DESC, w.number DESC",
        "w0.c, w0.created_at DESC, w0.number DESC")]
    [InlineData("sort=priority&direction=asc", $"0 AS c, {PriorityRank} AS c0",
        $"(SELECT 1), {PriorityRank}, w.number",
        "w0.c, w0.c0, w0.number")]
    [InlineData("sort=priority&direction=desc", $"0 AS c, {PriorityRank} AS c0",
        $"(SELECT 1), {PriorityRank} DESC, w.number DESC",
        "w0.c, w0.c0 DESC, w0.number DESC")]
    public async Task The_outermost_query_has_the_sort_of_the_page(
        string sort, string computed, string pageSort, string outerSort)
    {
        var sql = await ListSqlAsync(sort);

        // After the last join comes the sort and nothing else, so it belongs to the outermost query.
        Assert.EndsWith($" LEFT JOIN users AS u ON w0.assigned_technician_id = u.id ORDER BY {outerSort}", sql);
        Assert.Contains($", {computed} FROM work_orders AS w ORDER BY {pageSort} LIMIT ", sql);
    }

    /// <summary>The SQL that the API sends for the rows of the list, on one line.</summary>
    private async Task<string> ListSqlAsync(string sort)
    {
        var shop = await Shop.OpenAsync(fixture);
        var commands = new SentCommands();
        await using var factory = fixture
            .CreateFactory(
                fixture.ConnectionString,
                settings: [("Login:AttemptsPerMinute", "100000"), ("SampleData:Enabled", "false")])
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(commands))));
        using var client = factory.CreateClient();
        await client.LoginAsync(shop.Manager);

        await client.GetJsonAsync($"/api/work-orders?{sort}");

        var sql = Assert.Single(commands.Texts, text => text.Contains("OFFSET"));
        return Regex.Replace(sql, @"\s+", " ");
    }

    /// <summary>Keeps the text of every query that EF sends.</summary>
    private sealed class SentCommands : DbCommandInterceptor
    {
        public ConcurrentQueue<string> Texts { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Texts.Enqueue(command.CommandText);
            return ValueTask.FromResult(result);
        }
    }
}
