using WorkOrders.Application.Validation;
using WorkOrders.Domain;

namespace WorkOrders.Application.Customers;

public sealed class CreateCustomerHandler(IAppDbContext db)
{
    /// <summary>The validation filter has checked the request, so the name and the phone are there.</summary>
    public async Task<CustomerResponse> HandleAsync(CustomerRequest request, CancellationToken cancellationToken)
    {
        var customer = new Customer(
            request.Name!.Trim(),
            request.Phone!.Trim(),
            Rules.TrimToNull(request.Email),
            Rules.TrimToNull(request.Address));

        db.Customers.Add(customer);
        await db.SaveChangesAsync(cancellationToken);

        return CustomerResponse.From(customer);
    }
}
