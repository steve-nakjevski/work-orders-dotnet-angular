using WorkOrders.Application.Validation;

namespace WorkOrders.Application.WorkOrders;

/// <summary>No technician id means: take the technician off the order.</summary>
public sealed record AssignWorkOrderRequest(Guid? TechnicianId, int? Version) : IValidatedRequest
{
    public Dictionary<string, string[]> Validate() => new Rules().Required("version", Version).Errors;
}
