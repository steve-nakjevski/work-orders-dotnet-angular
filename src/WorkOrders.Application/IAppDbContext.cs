using Microsoft.EntityFrameworkCore;
using WorkOrders.Domain;

namespace WorkOrders.Application;

/// <summary>What the use cases need from the database. Infrastructure implements it.</summary>
public interface IAppDbContext
{
    DbSet<User> Users { get; }

    DbSet<Customer> Customers { get; }

    DbSet<WorkOrder> WorkOrders { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
