using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WorkOrders.Api.Tests.Auth;
using WorkOrders.Domain;
using WorkOrders.Infrastructure.Persistence;

namespace WorkOrders.Api.Tests.WorkOrders;

/// <summary>Addresses and request bodies of the work order endpoints, and a look at what was saved.</summary>
internal static class Orders
{
    public const string Url = "/api/work-orders";

    public static string UrlOf(Guid id) => $"{Url}/{id}";

    public static string AssigneeUrl(Guid id) => $"{UrlOf(id)}/assignee";

    public static string StatusUrl(Guid id) => $"{UrlOf(id)}/status";

    public static string NotesUrl(Guid id) => $"{UrlOf(id)}/notes";

    public static string LinesUrl(Guid id) => $"{UrlOf(id)}/lines";

    public static string LineUrl(Guid id, Guid lineId) => $"{LinesUrl(id)}/{lineId}";

    public static string LineUrl(Guid id, Guid lineId, int version) => $"{LineUrl(id, lineId)}?version={version}";

    /// <summary>The body of an edit that changes nothing, unless the test names what it changes.</summary>
    public static Dictionary<string, object?> EditBody(WorkOrder order, int? version = null) => new()
    {
        ["customerId"] = order.CustomerId,
        ["title"] = order.Title,
        ["description"] = order.Description,
        ["appliance"] = order.Appliance,
        ["priority"] = Name(order.Priority),
        ["dueDate"] = order.DueDate,
        ["version"] = version ?? order.Version,
    };

    public static Dictionary<string, object?> With(this Dictionary<string, object?> body, string field, object? value)
    {
        body[field] = value;
        return body;
    }

    public static Dictionary<string, object?> Without(this Dictionary<string, object?> body, string field)
    {
        body.Remove(field);
        return body;
    }

    /// <summary>A name as the API writes it: "waitForParts".</summary>
    public static string Name<TEnum>(TEnum value)
        where TEnum : struct, Enum => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    /// <summary>The order as it is in the database now, with its lines, notes and history.</summary>
    public static async Task<WorkOrder> SavedAsync(this ApiFixture fixture, Guid id)
    {
        await using var scope = fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.WorkOrders
            .AsNoTracking()
            .Include(order => order.Lines)
            .Include(order => order.Notes)
            .Include(order => order.History)
            .SingleAsync(order => order.Id == id, TestContext.Current.CancellationToken);
    }

    /// <summary>The messages of a 400 by field.</summary>
    public static async Task<JsonElement> ReadErrorsAsync(this HttpResponseMessage response)
    {
        var problem = await response.ReadJsonAsync();
        Assert.Equal("request.invalid", problem.GetProperty("code").GetString());
        return problem.GetProperty("errors");
    }
}
