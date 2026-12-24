using WorkOrders.Application.Validation;
using WorkOrders.Domain;

namespace WorkOrders.Application.WorkOrders;

/// <summary>Which actions need a comment is a rule of the order, so it isn't checked here.</summary>
public sealed record ChangeStatusRequest(StatusAction? Action, string? Comment, int? Version) : IValidatedRequest
{
    public Dictionary<string, string[]> Validate() =>
        new Rules()
            .Required("action", Action)
            .Defined("action", Action)
            .Optional("comment", Comment, Limits.TextMax)
            .Required("version", Version)
            .Errors;
}
