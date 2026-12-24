using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkOrders.Domain;
using WorkOrders.Infrastructure.Identity;

namespace WorkOrders.Infrastructure.Persistence.Configurations;

internal sealed class LoginAccountConfiguration : IEntityTypeConfiguration<LoginAccount>
{
    public void Configure(EntityTypeBuilder<LoginAccount> builder)
    {
        builder.ToTable("login_accounts");

        // The id is also the foreign key, so a login account can't exist without its user.
        builder.HasOne<User>()
            .WithOne()
            .HasForeignKey<LoginAccount>(account => account.Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
