using Microsoft.EntityFrameworkCore;
using WorkOrders.Domain;

namespace WorkOrders.Application.Customers;

public sealed class ArchiveCustomerHandler(IAppDbContext db)
{
    public async Task<Result<CustomerResponse>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var customer = await db.Customers.SingleOrDefaultAsync(customer => customer.Id == id, cancellationToken);
        if (customer is null)
        {
            return RequestErrors.NotFound;
        }

        customer.Archive();
        await db.SaveChangesAsync(cancellationToken);

        return CustomerResponse.From(customer);
    }
}
