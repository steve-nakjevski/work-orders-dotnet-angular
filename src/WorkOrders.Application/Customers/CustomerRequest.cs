using WorkOrders.Application.Validation;
using WorkOrders.Domain;

namespace WorkOrders.Application.Customers;

/// <summary>The body for a new customer and for an edit. An edit sends all four fields again.</summary>
public sealed record CustomerRequest(string? Name, string? Phone, string? Email, string? Address) : IValidatedRequest
{
    public Dictionary<string, string[]> Validate() =>
        new Rules()
            .Required("name", Name, Limits.CustomerNameMin, Limits.CustomerNameMax)
            .Required("phone", Phone, Limits.CustomerPhoneMin, Limits.CustomerPhoneMax)
            .OptionalEmail("email", Email, Limits.CustomerEmailMax)
            .Optional("address", Address, Limits.CustomerAddressMax)
            .Errors;
}
