using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkOrders.Domain;

namespace WorkOrders.Infrastructure.Persistence.Configurations;

internal sealed class WorkOrderConfiguration : IEntityTypeConfiguration<WorkOrder>
{
    public const string NumberSequence = "work_order_number";

    private const string WorkOrderId = "WorkOrderId";

    public void Configure(EntityTypeBuilder<WorkOrder> builder)
    {
        builder.ToTable("work_orders");

        // The entity creates its own id. Without this, EF Core takes a new row that already
        // has an id for an existing one and sends an UPDATE instead of an INSERT.
        builder.Property(order => order.Id).ValueGeneratedNever();

        builder.Property(order => order.Number).HasDefaultValueSql($"nextval('{NumberSequence}')");
        builder.HasIndex(order => order.Number).IsUnique();

        builder.Property(order => order.Title).HasMaxLength(Limits.TitleMax);
        builder.Property(order => order.Description).HasMaxLength(Limits.TextMax);
        builder.Property(order => order.Appliance).HasMaxLength(Limits.ApplianceMax);
        builder.Property(order => order.Priority).HasConversion<string>().HasMaxLength(20);
        builder.Property(order => order.Status).HasConversion<string>().HasMaxLength(20);

        // The order raises its version itself. EF Core adds "WHERE version = the loaded one" to the update,
        // so saving over someone else's change fails.
        builder.Property(order => order.Version).IsConcurrencyToken();

        builder.HasOne<Customer>().WithMany().HasForeignKey(order => order.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(order => order.AssignedTechnicianId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(order => order.CreatedBy).OnDelete(DeleteBehavior.Restrict);

        // The lines, notes and history rows don't know their order. The column exists only in the database.
        builder.HasMany(order => order.Lines).WithOne().HasForeignKey(WorkOrderId).IsRequired();
        builder.HasMany(order => order.Notes).WithOne().HasForeignKey(WorkOrderId).IsRequired();
        builder.HasMany(order => order.History).WithOne().HasForeignKey(WorkOrderId).IsRequired();
    }
}
