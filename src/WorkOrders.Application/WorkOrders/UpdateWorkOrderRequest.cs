using WorkOrders.Application.Validation;
using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

/// <summary>An edit sends all fields again, and the version of the order the manager was looking at.</summary>
public sealed record UpdateWorkOrderRequest(
    Guid? CustomerId,
    string? Title,
    string? Description,
    string? Appliance,
    Priority? Priority,
    DateOnly? DueDate,
    int? Version) : IValidatedRequest
{
    public Dictionary<string, string[]> Validate() =>
        new Rules()
            .Details(CustomerId, Title, Description, Appliance, Priority, DueDate)
            .Required("version", Version)
            .Errors;
}
