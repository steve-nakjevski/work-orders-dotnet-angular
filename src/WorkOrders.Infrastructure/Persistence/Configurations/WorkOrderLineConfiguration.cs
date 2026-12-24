using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkOrders.Domain;

namespace WorkOrders.Infrastructure.Persistence.Configurations;

internal sealed class WorkOrderLineConfiguration : IEntityTypeConfiguration<WorkOrderLine>
{
    public void Configure(EntityTypeBuilder<WorkOrderLine> builder)
    {
        // The request validation checks the full limits. These two are the safety net.
        builder.ToTable("work_order_lines", table =>
        {
            table.HasCheckConstraint("ck_work_order_lines_quantity", "quantity > 0");
            table.HasCheckConstraint("ck_work_order_lines_unit_price", "unit_price >= 0");
        });

        // See WorkOrderConfiguration for the reason.
        builder.Property(line => line.Id).ValueGeneratedNever();

        builder.Property(line => line.Kind).HasConversion<string>().HasMaxLength(20);
        builder.Property(line => line.Description).HasMaxLength(Limits.LineDescriptionMax);
        builder.Property(line => line.Quantity).HasPrecision(12, Limits.DecimalPlaces);
        builder.Property(line => line.UnitPrice).HasPrecision(12, Limits.DecimalPlaces);
    }
}
