using System.Text.Json.Serialization;
using WorkOrders.Application.Validation;

namespace WorkOrders.Application.WorkOrders;

/// <summary>
/// A null technician id means: take the technician off the order. The field itself must be in the
/// request, because a field that is left out or misspelled would otherwise read as that null.
/// </summary>
public sealed record AssignWorkOrderRequest(
    [property: JsonRequired] Guid? TechnicianId, int? Version) : IValidatedRequest
{
    public Dictionary<string, string[]> Validate() => new Rules().Required("version", Version).Errors;
}
