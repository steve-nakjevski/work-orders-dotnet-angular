using WorkOrders.Api.Auth;
using WorkOrders.Api.Errors;
using WorkOrders.Application.WorkOrders;
using WorkOrders.Domain;

namespace WorkOrders.Api.WorkOrders;

internal static class WorkOrderEndpoints
{
    private const string ExcelContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    /// <summary>
    /// Both roles may call these, except creating an order and the export. Which orders a technician gets is decided
    /// in the query, and what a role may do with an order is decided by the order. That is why a
    /// technician gets 404 for someone else's order and 403 for a manager's action on an own one.
    /// </summary>
    public static void MapWorkOrderEndpoints(this IEndpointRouteBuilder api)
    {
        var orders = api.MapGroup("/work-orders");

        orders.MapGet("", async (
            [AsParameters] WorkOrderListQuery query, GetWorkOrdersHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(await handler.HandleAsync(query, cancellationToken)));

        // The filters and the sort are those of the list. Page and page size are ignored.
        orders.MapGet("/export", async (
            [AsParameters] WorkOrderListQuery query, ExportWorkOrdersHandler handler, CancellationToken cancellationToken) =>
        {
            var result = await handler.HandleAsync(query, cancellationToken);
            return result.IsSuccess
                ? Results.File(result.Value.Content, ExcelContentType, result.Value.Name)
                : Problems.FromError(result.Error);
        }).RequireAuthorization(AuthSetup.ManagerPolicy);

        orders.MapGet("/{id:guid}", async (
            Guid id, GetWorkOrderHandler handler, CancellationToken cancellationToken) =>
            Answer(await handler.HandleAsync(id, cancellationToken)));

        orders.MapPut("/{id:guid}", async (
            Guid id, UpdateWorkOrderRequest request, UpdateWorkOrderHandler handler, CancellationToken cancellationToken) =>
            Answer(await handler.HandleAsync(id, request, cancellationToken)));

        orders.MapPost("", async (
            CreateWorkOrderRequest request, CreateWorkOrderHandler handler, CancellationToken cancellationToken) =>
        {
            var result = await handler.HandleAsync(request, cancellationToken);
            return result.IsSuccess
                ? Results.Created($"/api/work-orders/{result.Value.Id}", result.Value)
                : Problems.FromError(result.Error);
        }).RequireAuthorization(AuthSetup.ManagerPolicy);

        orders.MapPut("/{id:guid}/assignee", async (
            Guid id, AssignWorkOrderRequest request, AssignWorkOrderHandler handler, CancellationToken cancellationToken) =>
            Answer(await handler.HandleAsync(id, request, cancellationToken)));

        orders.MapPost("/{id:guid}/status", async (
            Guid id, ChangeStatusRequest request, ChangeStatusHandler handler, CancellationToken cancellationToken) =>
            Answer(await handler.HandleAsync(id, request, cancellationToken)));

        orders.MapPost("/{id:guid}/notes", async (
            Guid id, AddNoteRequest request, AddNoteHandler handler, CancellationToken cancellationToken) =>
            Answer(await handler.HandleAsync(id, request, cancellationToken)));

        orders.MapPost("/{id:guid}/lines", async (
            Guid id, AddLineRequest request, AddLineHandler handler, CancellationToken cancellationToken) =>
            Answer(await handler.HandleAsync(id, request, cancellationToken)));

        orders.MapPut("/{id:guid}/lines/{lineId:guid}", async (
            Guid id, Guid lineId, UpdateLineRequest request, UpdateLineHandler handler, CancellationToken cancellationToken) =>
            Answer(await handler.HandleAsync(id, lineId, request, cancellationToken)));

        orders.MapDelete("/{id:guid}/lines/{lineId:guid}", async (
            Guid id,
            Guid lineId,
            [AsParameters] RemoveLineRequest request,
            RemoveLineHandler handler,
            CancellationToken cancellationToken) =>
            Answer(await handler.HandleAsync(id, lineId, request, cancellationToken)));
    }

    private static IResult Answer(Result<WorkOrderResponse> result) =>
        result.IsSuccess ? Results.Ok(result.Value) : Problems.FromError(result.Error);
}
