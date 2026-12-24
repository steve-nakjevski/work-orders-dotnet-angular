using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Application;
using WorkOrders.Domain;
using WorkOrders.Infrastructure.Identity;
using WorkOrders.Infrastructure.Persistence.Configurations;

namespace WorkOrders.Infrastructure.Persistence;

/// <summary>
/// The base class adds the Identity tables for users without roles.
/// </summary>
internal sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityUserContext<LoginAccount, Guid>(options), IAppDbContext
{
    // The base class already has a set named Users, and it holds the login accounts.
    public DbSet<User> DomainUsers => Set<User>();

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();

    DbSet<User> IAppDbContext.Users => DomainUsers;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<IdentityUserClaim<Guid>>().ToTable("login_account_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("login_account_external_logins");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("login_account_tokens");

        builder.HasSequence<int>(WorkOrderConfiguration.NumberSequence);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Last, so it also renames what the lines above and the base class set up.
        SnakeCaseNames.ApplyTo(builder.Model);
    }
}
