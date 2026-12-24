using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkOrders.Domain;

namespace WorkOrders.Infrastructure.Persistence.Configurations;

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers");

        // See WorkOrderConfiguration for the reason.
        builder.Property(customer => customer.Id).ValueGeneratedNever();

        builder.Property(customer => customer.Name).HasMaxLength(Limits.CustomerNameMax);
        builder.Property(customer => customer.Phone).HasMaxLength(Limits.CustomerPhoneMax);
        builder.Property(customer => customer.Email).HasMaxLength(Limits.CustomerEmailMax);
        builder.Property(customer => customer.Address).HasMaxLength(Limits.CustomerAddressMax);
    }
}
