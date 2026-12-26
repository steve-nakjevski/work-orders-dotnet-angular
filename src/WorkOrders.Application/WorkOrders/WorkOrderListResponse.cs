namespace WorkOrders.Application.WorkOrders;

/// <summary>
/// One page of the work order list. Today is the day at the company, so the page can say
/// "3 days late" or "Due tomorrow" without asking the clock of the browser.
/// </summary>
public sealed record WorkOrderListResponse(
    IReadOnlyList<WorkOrderListItem> Items, int Page, int PageSize, int Total, DateOnly Today);
