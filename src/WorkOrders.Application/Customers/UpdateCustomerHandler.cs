using Microsoft.EntityFrameworkCore;
using WorkOrders.Application.Validation;
using WorkOrders.Domain;

namespace WorkOrders.Application.Customers;

/// <summary>A customer has no version. When two managers edit the same customer, the last save wins.</summary>
public sealed class UpdateCustomerHandler(IAppDbContext db)
{
    public async Task<Result<CustomerResponse>> HandleAsync(
        Guid id, CustomerRequest request, CancellationToken cancellationToken)
    {
        var customer = await db.Customers.SingleOrDefaultAsync(customer => customer.Id == id, cancellationToken);
        if (customer is null)
        {
            return RequestErrors.NotFound;
        }

        customer.Update(
            request.Name!.Trim(),
            request.Phone!.Trim(),
            Rules.TrimToNull(request.Email),
            Rules.TrimToNull(request.Address));
        await db.SaveChangesAsync(cancellationToken);

        return CustomerResponse.From(customer);
    }
}
