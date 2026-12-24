using WorkOrders.Domain;

namespace WorkOrders.Application.Customers;

public sealed record CustomerResponse(
    Guid Id, string Name, string Phone, string? Email, string? Address, bool IsArchived)
{
    public static CustomerResponse From(Customer customer) =>
        new(customer.Id, customer.Name, customer.Phone, customer.Email, customer.Address, customer.IsArchived);
}
