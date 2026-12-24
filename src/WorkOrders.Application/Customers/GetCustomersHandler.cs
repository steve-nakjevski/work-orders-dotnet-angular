using Microsoft.EntityFrameworkCore;
using WorkOrders.Application.Validation;

namespace WorkOrders.Application.Customers;

public sealed class GetCustomersHandler(IAppDbContext db)
{
    public async Task<PagedResponse<CustomerResponse>> HandleAsync(
        CustomerListQuery query, CancellationToken cancellationToken)
    {
        var customers = db.Customers.AsNoTracking();

        if (query.IncludeArchived != true)
        {
            customers = customers.Where(customer => !customer.IsArchived);
        }

        if (Rules.TrimToNull(query.Search) is { } search)
        {
            // Lower case on both sides, because the search doesn't care about case.
            var text = search.ToLowerInvariant();
            customers = customers.Where(customer => customer.Name.ToLower().Contains(text));
        }

        return await customers
            .OrderBy(customer => customer.Name)
            .ThenBy(customer => customer.Id)
            .Select(customer => new CustomerResponse(
                customer.Id, customer.Name, customer.Phone, customer.Email, customer.Address, customer.IsArchived))
            .ToPageAsync(query.Page, query.PageSize, cancellationToken);
    }
}
