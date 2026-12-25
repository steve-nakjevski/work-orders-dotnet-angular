using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Api.Tests.Time;
using WorkOrders.Domain;
using WorkOrders.Infrastructure.Persistence;

namespace WorkOrders.Api.Tests.Seeding;

/// <summary>
/// The browser demo has no server, so it brings the sample data as a file. This test runs the seeder and
/// compares the file with what the seeder made. After a change of the seeder, write the file again:
/// run this test once with the environment variable UPDATE_DEMO_DATA=1.
/// </summary>
public sealed class DemoSampleDataTests(ApiFixture fixture)
{
    // Early in the morning, before the first working hour. The demo moves the dates by whole days,
    // so at any time of a day nothing in the data is in the future.
    private static readonly DateOnly Today = new(2026, 6, 15);
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 5, 0, 0, TimeSpan.Zero);

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        // Keeps letters like ü readable. The file is JSON in a script bundle, never part of a page.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_file_of_the_demo_is_what_the_seeder_makes()
    {
        var path = Path.Combine(Repository.FindRoot(), "web", "src", "demo", "sample-data.json");
        var seeded = await SeedAsync();

        if (Environment.GetEnvironmentVariable("UPDATE_DEMO_DATA") == "1")
        {
            await File.WriteAllTextAsync(path, seeded, Cancellation);
        }

        Assert.Equal(await File.ReadAllTextAsync(path, Cancellation), seeded);
    }

    private async Task<string> SeedAsync()
    {
        var connectionString = await fixture.CreateDatabaseAsync("seeded_for_demo");
        await using var factory = fixture.CreateFactory(connectionString)
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(
                services => services.AddSingleton<TimeProvider>(new FixedTime(Now))));
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var emails = await db.Users.ToDictionaryAsync(login => login.Id, login => login.Email!, Cancellation);
        var users = await db.DomainUsers
            .AsNoTracking()
            .OrderBy(user => user.Role)
            .ThenBy(user => user.DisplayName)
            .ToListAsync(Cancellation);
        var customers = await db.Customers
            .AsNoTracking()
            .OrderBy(customer => customer.Name)
            .ThenBy(customer => customer.Phone)
            .ToListAsync(Cancellation);
        var orders = await db.WorkOrders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(order => order.Lines)
            .Include(order => order.Notes)
            .Include(order => order.History)
            .OrderBy(order => order.Number)
            .ToListAsync(Cancellation);

        // The ids are new in every run, so the file has small numbers instead.
        var userIds = users.Select((user, index) => (user.Id, index + 1)).ToDictionary();
        var customerIds = customers.Select((customer, index) => (customer.Id, index + 1)).ToDictionary();

        var userRows = users.Select(user => new
        {
            Id = userIds[user.Id],
            user.DisplayName,
            Email = emails[user.Id],
            user.Role,
            user.IsActive,
        });
        var customerRows = customers.Select(customer => new
        {
            Id = customerIds[customer.Id],
            customer.Name,
            customer.Phone,
            customer.Email,
            customer.Address,
            customer.IsArchived,
        });

        return $$"""
            {
              "today": "{{Today:yyyy-MM-dd}}",
              "users": [
            {{Rows(userRows)}}
              ],
              "customers": [
            {{Rows(customerRows)}}
              ],
              "orders": [
            {{Rows(orders.Select(order => ToRow(order, userIds, customerIds)))}}
              ]
            }

            """;
    }

    private static object ToRow(WorkOrder order, Dictionary<Guid, int> userIds, Dictionary<Guid, int> customerIds) => new
    {
        order.Number,
        CustomerId = customerIds[order.CustomerId],
        order.Title,
        order.Description,
        order.Appliance,
        order.Priority,
        order.Status,
        TechnicianId = IdOf(order.AssignedTechnicianId, userIds),
        order.DueDate,
        order.CreatedAt,
        CreatedBy = userIds[order.CreatedBy],
        order.CompletedAt,
        order.Version,
        // Lines have no time, and the ids of one moment have no fixed order.
        Lines = order.Lines
            .OrderBy(line => line.Kind)
            .ThenBy(line => line.Description, StringComparer.Ordinal)
            .ThenBy(line => line.Quantity)
            .ThenBy(line => line.UnitPrice)
            .Select(line => new { line.Kind, line.Description, line.Quantity, line.UnitPrice }),
        Notes = order.Notes
            .OrderBy(note => note.CreatedAt)
            .ThenBy(note => note.Text, StringComparer.Ordinal)
            .Select(note => new { AuthorId = userIds[note.AuthorId], note.Text, note.CreatedAt }),
        History = order.History
            .OrderBy(entry => entry.ChangedAt)
            .ThenBy(entry => entry.Action)
            .Select(entry => new
            {
                entry.Action,
                entry.FromStatus,
                entry.ToStatus,
                FromTechnicianId = IdOf(entry.FromTechnicianId, userIds),
                ToTechnicianId = IdOf(entry.ToTechnicianId, userIds),
                entry.Comment,
                ChangedBy = userIds[entry.ChangedBy],
                entry.ChangedAt,
            }),
    };

    private static int? IdOf(Guid? id, Dictionary<Guid, int> ids) => id is { } value ? ids[value] : null;

    /// <summary>One row on each line, so a change of the seeder shows as a readable difference.</summary>
    private static string Rows(IEnumerable<object> rows) =>
        string.Join(",\n", rows.Select(row => $"    {JsonSerializer.Serialize(row, Options)}"));
}
