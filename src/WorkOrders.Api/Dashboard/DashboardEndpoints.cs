using WorkOrders.Application.Dashboard;

namespace WorkOrders.Api.Dashboard;

internal static class DashboardEndpoints
{
    public static void MapDashboardEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/dashboard", async (GetDashboardHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(await handler.HandleAsync(cancellationToken)));
    }
}
