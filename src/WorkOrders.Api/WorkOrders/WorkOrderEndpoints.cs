using WorkOrders.Api.Errors;
using WorkOrders.Application.WorkOrders;
using WorkOrders.Domain;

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

        orders.MapGet("/{id:guid}", async (
            Guid id, GetWorkOrderHandler handler, CancellationToken cancellationToken) =>
            Answer(await handler.HandleAsync(id, cancellationToken)));

        orders.MapPut("/{id:guid}", async (
            Guid id, UpdateWorkOrderRequest request, UpdateWorkOrderHandler handler, CancellationToken cancellationToken) =>
            Answer(await handler.HandleAsync(id, request, cancellationToken)));
    }

    private static IResult Answer(Result<WorkOrderResponse> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : Problems.FromError(result.Error);
}
