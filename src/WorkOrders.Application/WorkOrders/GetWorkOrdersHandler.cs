namespace WorkOrders.Application.WorkOrders;

public sealed class GetWorkOrdersHandler(WorkOrderSearch search, CompanyTime companyTime)
{
    public async Task<WorkOrderListResponse> HandleAsync(WorkOrderListQuery query, CancellationToken cancellationToken)
    {
        var page = await search.Sorted(query)
            .ToPageAsync(query.Page, query.PageSize, search.ToItems, cancellationToken);

        return new WorkOrderListResponse(page.Items, page.Page, page.PageSize, page.Total, companyTime.Today);
    }
}
