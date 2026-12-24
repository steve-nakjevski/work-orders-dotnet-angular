using WorkOrders.Application.Validation;
using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

public sealed record CreateWorkOrderRequest(
    Guid? CustomerId,
    string? Title,
    string? Description,
    string? Appliance,
    Priority? Priority,
    DateOnly? DueDate) : IValidatedRequest
{
    public Dictionary<string, string[]> Validate() =>
        new Rules().Details(CustomerId, Title, Description, Appliance, Priority, DueDate).Errors;
}
