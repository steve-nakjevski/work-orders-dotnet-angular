using WorkOrders.Application.WorkOrders;
using WorkOrders.Domain;

namespace WorkOrders.Application.Dashboard;

/// <summary>
/// The days are days at the company. The page puts them into the links of the numbers,
/// so it doesn't have to know the company's time zone.
/// </summary>
/// <param name="CompletedPerWeek">Eight weeks, the oldest first and the current week last.</param>
/// <param name="OpenPerTechnician">For a manager. A technician gets null.</param>
/// <param name="NeedsAttention">Up to five open orders with a due date, the earliest first, as rows of the list.</param>
public sealed record DashboardResponse(
    DateOnly Today,
    IReadOnlyList<OpenCount> Open,
    int Overdue,
    DueThisWeek DueThisWeek,
    DoneOnTime DoneOnTime,
    int CompletedThisMonth,
    DateOnly MonthStart,
    DateOnly MonthEnd,
    IReadOnlyList<WeekCount> CompletedPerWeek,
    IReadOnlyList<TechnicianCount>? OpenPerTechnician,
    IReadOnlyList<WorkOrderListItem> NeedsAttention);

public sealed record OpenCount(WorkOrderStatus Status, int Count);

/// <summary>The open orders that are due from Monday to Sunday of this week, and how many of them are due today.</summary>
public sealed record DueThisWeek(DateOnly From, DateOnly To, int Count, int DueToday);

/// <summary>Of the orders completed this month that have a due date, how many were completed by that date.</summary>
public sealed record DoneOnTime(int OnTime, int WithDueDate);

/// <summary>The orders completed in one week, from Monday to Sunday.</summary>
public sealed record WeekCount(DateOnly From, DateOnly To, int Count);

/// <summary>The open orders of one technician.</summary>
public sealed record TechnicianCount(Guid TechnicianId, string Name, int Count);
