using WorkOrders.Application.WorkOrders;

namespace WorkOrders.Api.WorkOrders;

internal static class WorkOrderEndpoints
{
    /// <summary>
    /// Both roles may call these. Which orders a technician gets is decided in the query, not by a policy.
    /// </summary>
    public static void MapWorkOrderEndpoints(this IEndpointRouteBuilder api)
    {
        var orders = api.MapGroup("/work-orders");

        orders.MapGet("", async (
            [AsParameters] WorkOrderListQuery query, GetWorkOrdersHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(await handler.HandleAsync(query, cancellationToken)));
    }
}
