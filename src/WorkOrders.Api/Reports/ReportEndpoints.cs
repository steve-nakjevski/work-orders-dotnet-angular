using WorkOrders.Api.Auth;
using WorkOrders.Application.Reports;

namespace WorkOrders.Api.Reports;

internal static class ReportEndpoints
{
    public static void MapReportEndpoints(this IEndpointRouteBuilder api)
    {
        api.MapGet("/reports/monthly", async (
                [AsParameters] MonthlyReportRequest request, GetMonthlyReportHandler handler, CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(request, cancellationToken)))
            .RequireAuthorization(AuthSetup.ManagerPolicy);
    }
}
