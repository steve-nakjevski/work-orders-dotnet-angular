using Microsoft.EntityFrameworkCore;
using WorkOrders.Application.WorkOrders;
using WorkOrders.Domain;

namespace WorkOrders.Application.Dashboard;

/// <summary>
/// Every number is counted with the filter code of the list, so it can't differ from the list that its link opens.
/// Where a chart would need one query per bar, one query brings all of them: the open orders are grouped
/// by status and by technician, and the completed orders of the eight weeks and the month are read once.
/// </summary>
public sealed class GetDashboardHandler(
    IAppDbContext db, ICurrentUser user, WorkOrderSearch search, CompanyTime companyTime)
{
    private const int Weeks = 8;
    private const int NeedsAttentionRows = 5;
    private const int NeedsAttentionDays = 7;

    private static readonly WorkOrderStatus[] OpenStatuses =
    [
        WorkOrderStatus.New,
        WorkOrderStatus.Assigned,
        WorkOrderStatus.InProgress,
        WorkOrderStatus.WaitingForParts,
    ];

    private static readonly WorkOrderListQuery NoFilter =
        new(null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null);

    private static readonly WorkOrderListQuery OpenOrders =
        NoFilter with { Status = [.. OpenStatuses.Select(status => status.ToString())] };

    public async Task<DashboardResponse> HandleAsync(CancellationToken cancellationToken)
    {
        var today = companyTime.Today;
        var monday = companyTime.StartOfWeek(today);
        var sunday = monday.AddDays(6);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var mondays = Enumerable.Range(1 - Weeks, Weeks).Select(week => monday.AddDays(7 * week)).ToList();

        var open = await OpenPerStatusAsync(cancellationToken);
        var overdue = await CountAsync(NoFilter with { Overdue = true }, cancellationToken);
        var dueThisWeek = await CountAsync(OpenOrders with { DueFrom = monday, DueTo = sunday }, cancellationToken);
        var dueToday = await CountAsync(OpenOrders with { DueFrom = today, DueTo = today }, cancellationToken);

        // One read for both charts. The eight weeks start before the month, and the month can end after this week.
        var completed = await search
            .Filtered(NoFilter with { CompletedFrom = mondays[0], CompletedTo = monthEnd > sunday ? monthEnd : sunday })
            .Select(order => new Completion(order.CompletedAt!.Value, order.DueDate))
            .ToListAsync(cancellationToken);
        var completedThisMonth = Between(completed, monthStart, monthEnd);
        var doneOnTime = new DoneOnTime(
            completedThisMonth.Count(order => order.DueDate is { } dueDate && WorkOrder.WasOnTime(dueDate, DayOf(order))),
            completedThisMonth.Count(order => order.DueDate is not null));
        var completedPerWeek = mondays
            .Select(from => new WeekCount(from, from.AddDays(6), Between(completed, from, from.AddDays(6)).Count))
            .ToList();

        var openPerTechnician = user.Role == Role.Manager ? await OpenPerTechnicianAsync(cancellationToken) : null;
        var needsAttention = await NeedsAttentionAsync(cancellationToken);

        return new DashboardResponse(
            today,
            open,
            overdue,
            new DueThisWeek(monday, sunday, dueThisWeek, dueToday),
            doneOnTime,
            completedThisMonth.Count,
            monthStart,
            monthEnd,
            completedPerWeek,
            openPerTechnician,
            needsAttention);
    }

    private Task<int> CountAsync(WorkOrderListQuery filter, CancellationToken cancellationToken) =>
        search.Filtered(filter).CountAsync(cancellationToken);

    private async Task<List<OpenCount>> OpenPerStatusAsync(CancellationToken cancellationToken)
    {
        var counts = await search.Filtered(OpenOrders)
            .GroupBy(order => order.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Status, group => group.Count, cancellationToken);

        // A status without orders is in no group, and its card still shows a 0.
        return [.. OpenStatuses.Select(status => new OpenCount(status, counts.GetValueOrDefault(status)))];
    }

    /// <summary>
    /// Everyone who holds an open order gets a number, also a technician who left and a user who is a manager now.
    /// Without them, the numbers and the orders without a technician would not add up to the open orders.
    /// The active technicians without an open order get a 0.
    /// </summary>
    private async Task<List<TechnicianCount>> OpenPerTechnicianAsync(CancellationToken cancellationToken)
    {
        var counts = await search.Filtered(OpenOrders)
            .Where(order => order.AssignedTechnicianId != null)
            .GroupBy(order => order.AssignedTechnicianId!.Value)
            .Select(group => new { TechnicianId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.TechnicianId, group => group.Count, cancellationToken);

        var holders = counts.Keys.ToList();
        var people = await db.Users
            .AsNoTracking()
            .Where(person => holders.Contains(person.Id) || (person.Role == Role.Technician && person.IsActive))
            .OrderBy(person => person.DisplayName)
            .ThenBy(person => person.Id)
            .Select(person => new { person.Id, person.DisplayName })
            .ToListAsync(cancellationToken);

        // This sort keeps the order of the names for technicians with the same count.
        return [.. people
            .Select(person => new TechnicianCount(person.Id, person.DisplayName, counts.GetValueOrDefault(person.Id)))
            .OrderByDescending(technician => technician.Count)];
    }

    /// <summary>
    /// The open orders that are overdue or due in the next seven days, the earliest first.
    /// The due filter of the list leaves out the orders without a due date.
    /// </summary>
    private Task<List<WorkOrderListItem>> NeedsAttentionAsync(CancellationToken cancellationToken)
    {
        var earliest = search
            .Sorted(OpenOrders with
            {
                DueTo = companyTime.Today.AddDays(NeedsAttentionDays),
                Sort = nameof(WorkOrderSort.DueDate),
                Direction = nameof(SortDirection.Asc),
            })
            .Take(NeedsAttentionRows);

        return search.ToItems(earliest).ToListAsync(cancellationToken);
    }

    /// <summary>The same borders as the completed filter of the list: a day ends where the next one starts.</summary>
    private List<Completion> Between(List<Completion> completed, DateOnly from, DateOnly to)
    {
        var start = companyTime.StartOf(from);
        var end = companyTime.StartOf(to.AddDays(1));

        return [.. completed.Where(order => order.CompletedAt >= start && order.CompletedAt < end)];
    }

    private DateOnly DayOf(Completion order) => DateOnly.FromDateTime(companyTime.ClockAt(order.CompletedAt));

    private sealed record Completion(DateTimeOffset CompletedAt, DateOnly? DueDate);
}
