using Microsoft.EntityFrameworkCore;
using WorkOrders.Domain;

namespace WorkOrders.Application.Customers;

public sealed class GetCustomerHandler(IAppDbContext db)
{
    public async Task<Result<CustomerResponse>> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        var customer = await db.Customers
            .AsNoTracking()
            .SingleOrDefaultAsync(customer => customer.Id == id, cancellationToken);

        return customer is null ? RequestErrors.NotFound : CustomerResponse.From(customer);
    }
}
