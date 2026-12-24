using WorkOrders.Api.Auth;
using WorkOrders.Application.Technicians;

namespace WorkOrders.Api.Technicians;

internal static class TechnicianEndpoints
{
    public static void MapTechnicianEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/technicians", async (GetTechniciansHandler handler, CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(cancellationToken)))
            .RequireAuthorization(AuthSetup.ManagerPolicy);
    }
}
