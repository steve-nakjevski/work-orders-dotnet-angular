using WorkOrders.Application.Validation;
using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

public sealed record AddNoteRequest(string? Text) : IValidatedRequest
{
    public Dictionary<string, string[]> Validate() => new Rules().Required("text", Text, 1, Limits.TextMax).Errors;
}
