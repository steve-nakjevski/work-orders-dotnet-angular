using WorkOrders.Application.Validation;
using WorkOrders.Domain;

namespace WorkOrders.Application.Customers;

/// <summary>The query string of the customer list.</summary>
public sealed record CustomerListQuery(string? Search, bool? IncludeArchived, int? Page, int? PageSize)
    : IValidatedRequest
{
    public Dictionary<string, string[]> Validate() =>
        new Rules()
            .Optional("search", Search, Limits.SearchMax)
            .Page(Page, PageSize)
            .Errors;
}
