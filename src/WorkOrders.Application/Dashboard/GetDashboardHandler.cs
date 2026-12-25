using Microsoft.EntityFrameworkCore;
using WorkOrders.Application.WorkOrders;
using WorkOrders.Domain;

namespace WorkOrders.Application.Dashboard;

/// <summary>
/// Every number is a count of the list with the filter that the number links to. One grouped query
/// would be faster, but it would be a second way to count, and the two could drift apart.
/// </summary>
public sealed class GetDashboardHandler(WorkOrderSearch search, CompanyTime companyTime)
{
    private static readonly WorkOrderStatus[] OpenStatuses =
    [
        WorkOrderStatus.New,
        WorkOrderStatus.Assigned,
        WorkOrderStatus.InProgress,
        WorkOrderStatus.WaitingForParts,
    ];

    private static readonly WorkOrderListQuery NoFilter =
        new(null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null);

    public async Task<DashboardResponse> HandleAsync(CancellationToken cancellationToken)
    {
        var today = companyTime.Today;
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);

        var open = new List<OpenCount>();
        foreach (var status in OpenStatuses)
        {
            var count = await CountAsync(NoFilter with { Status = [status.ToString()] }, cancellationToken);
            open.Add(new OpenCount(status, count));
        }

        return new DashboardResponse(
            open,
            await CountAsync(NoFilter with { Overdue = true }, cancellationToken),
            await CountAsync(NoFilter with { CompletedFrom = monthStart, CompletedTo = monthEnd }, cancellationToken),
            monthStart,
            monthEnd);
    }

    private Task<int> CountAsync(WorkOrderListQuery filter, CancellationToken cancellationToken) =>
        search.Filtered(filter).CountAsync(cancellationToken);
}
