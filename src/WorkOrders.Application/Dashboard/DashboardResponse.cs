using WorkOrders.Domain;

namespace WorkOrders.Application.Dashboard;

/// <summary>
/// The month days are days at the company. The page puts them into the link of
/// "completed this month", so it doesn't have to know the company's time zone.
/// </summary>
public sealed record DashboardResponse(
    IReadOnlyList<OpenCount> Open,
    int Overdue,
    int CompletedThisMonth,
    DateOnly MonthStart,
    DateOnly MonthEnd);

public sealed record OpenCount(WorkOrderStatus Status, int Count);
