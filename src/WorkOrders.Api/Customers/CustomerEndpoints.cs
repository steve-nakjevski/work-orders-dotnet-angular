using WorkOrders.Api.Auth;
using WorkOrders.Api.Errors;
using WorkOrders.Application.Customers;

namespace WorkOrders.Api.Customers;

internal static class CustomerEndpoints
{
    public static void MapCustomerEndpoints(this IEndpointRouteBuilder api)
    {
        var customers = api.MapGroup("/customers").RequireAuthorization(AuthSetup.ManagerPolicy);

        customers.MapGet("", async (
            [AsParameters] CustomerListQuery query, GetCustomersHandler handler, CancellationToken cancellationToken) =>
            TypedResults.Ok(await handler.HandleAsync(query, cancellationToken)));

        customers.MapPost("", async (
            CustomerRequest request, CreateCustomerHandler handler, CancellationToken cancellationToken) =>
        {
            var customer = await handler.HandleAsync(request, cancellationToken);
            return TypedResults.Created($"/api/customers/{customer.Id}", customer);
        });

        customers.MapGet("/{id:guid}", async (
            Guid id, GetCustomerHandler handler, CancellationToken cancellationToken) =>
        {
            var result = await handler.HandleAsync(id, cancellationToken);
            return result.IsSuccess ? Results.Ok(result.Value) : Problems.FromError(result.Error);
        });

        customers.MapPut("/{id:guid}", async (
            Guid id, CustomerRequest request, UpdateCustomerHandler handler, CancellationToken cancellationToken) =>
        {
            var result = await handler.HandleAsync(id, request, cancellationToken);
            return result.IsSuccess ? Results.Ok(result.Value) : Problems.FromError(result.Error);
        });

        customers.MapPost("/{id:guid}/archive", async (
            Guid id, ArchiveCustomerHandler handler, CancellationToken cancellationToken) =>
        {
            var result = await handler.HandleAsync(id, cancellationToken);
            return result.IsSuccess ? Results.Ok(result.Value) : Problems.FromError(result.Error);
        });
    }
}
