namespace WorkOrders.Application.WorkOrders;

public sealed class GetWorkOrdersHandler(WorkOrderSearch search)
{
    public Task<PagedResponse<WorkOrderListItem>> HandleAsync(
        WorkOrderListQuery query, CancellationToken cancellationToken) =>
        search.Sorted(query).ToPageAsync(query.Page, query.PageSize, search.ToItems, cancellationToken);
}
