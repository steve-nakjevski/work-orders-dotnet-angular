using WorkOrders.Api.Tests.Auth;
using WorkOrders.Api.Tests.Persistence;
using WorkOrders.Api.Tests.WorkOrders;
using WorkOrders.Domain;

namespace WorkOrders.Api.Tests.Dashboard;

/// <summary>
/// The dashboard shows four statuses, eight weeks and a bar for every technician.
/// This counts the queries of one request, so a query of its own for every status, week or bar is seen.
/// </summary>
public sealed class DashboardSqlTests(ApiFixture fixture)
{
    // Every request starts with the check of the session. Then come the open orders by status, the overdue
    // orders, those due this week, those due today, the completed orders and the rows that need attention.
    // A manager also gets the open orders by technician, and the names for them.
    [Theory]
    [InlineData(Role.Manager, 9)]
    [InlineData(Role.Technician, 7)]
    public async Task One_request_sends_a_fixed_number_of_queries(Role role, int queries)
    {
        // Three technicians hold open orders, so there are three bars and three rows that need attention.
        var shop = await Shop.OpenAsync(fixture);
        var today = shop.Today();
        await shop.SaveAsync(
            shop.OrderIn(WorkOrderStatus.Assigned, dueDate: today),
            shop.OrderIn(WorkOrderStatus.InProgress, await shop.AnotherTechnicianAsync("Lena Brandt"), dueDate: today),
            shop.OrderIn(WorkOrderStatus.WaitingForParts, await shop.AnotherTechnicianAsync("Emil Hartmann"), dueDate: today));
        var commands = new SentCommands();
        await using var api = commands.CreateApi(fixture);
        using var client = api.CreateClient();
        await client.LoginAsync(role == Role.Manager ? shop.Manager : shop.Technician);
        commands.Texts.Clear();

        await client.GetJsonAsync(DashboardAnswer.Url);

        Assert.Equal(queries, commands.Texts.Count);
    }
}
