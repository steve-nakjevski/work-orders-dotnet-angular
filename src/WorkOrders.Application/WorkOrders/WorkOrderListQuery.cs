using WorkOrders.Application.Validation;
using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

public enum WorkOrderSort
{
    Number,
    Priority,
    DueDate,
    CreatedAt,
}

public enum SortDirection
{
    Asc,
    Desc,
}

/// <summary>
/// The query string of the work order list. The date filters include both ends. Created and completed
/// are days at the company, a due date is compared as it is.
/// Status, priority, sort and direction are names like "waitingForParts", written as in the JSON.
/// </summary>
public sealed record WorkOrderListQuery(
    string[]? Status,
    string? Priority,
    Guid? TechnicianId,
    Guid? CustomerId,
    bool? Overdue,
    DateOnly? CreatedFrom,
    DateOnly? CreatedTo,
    DateOnly? CompletedFrom,
    DateOnly? CompletedTo,
    DateOnly? DueFrom,
    DateOnly? DueTo,
    string? Search,
    string? Sort,
    string? Direction,
    int? Page,
    int? PageSize)
    : IValidatedRequest
{
    public Dictionary<string, string[]> Validate()
    {
        var rules = new Rules()
            .Choice<Priority>("priority", Priority)
            .Day("createdFrom", CreatedFrom)
            .Day("createdTo", CreatedTo)
            .Day("completedFrom", CompletedFrom)
            .Day("completedTo", CompletedTo)
            .Day("dueFrom", DueFrom)
            .Day("dueTo", DueTo)
            .Optional("search", Search, Limits.SearchMax)
            .Choice<WorkOrderSort>("sort", Sort)
            .Choice<SortDirection>("direction", Direction)
            .Page(Page, PageSize);

        foreach (var status in Status ?? [])
        {
            rules.Choice<WorkOrderStatus>("status", status);
        }

        return rules.Errors;
    }
}
