using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkOrders.Domain;

namespace WorkOrders.Infrastructure.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");

        // See WorkOrderConfiguration for the reason.
        builder.Property(user => user.Id).ValueGeneratedNever();

        builder.Property(user => user.DisplayName).HasMaxLength(Limits.UserDisplayNameMax);
        builder.Property(user => user.Role).HasConversion<string>().HasMaxLength(20);
    }
}
