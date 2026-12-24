using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkOrders.Domain;

namespace WorkOrders.Infrastructure.Persistence.Configurations;

internal sealed class WorkOrderHistoryEntryConfiguration : IEntityTypeConfiguration<WorkOrderHistoryEntry>
{
    public void Configure(EntityTypeBuilder<WorkOrderHistoryEntry> builder)
    {
        builder.ToTable("work_order_history");

        // See WorkOrderConfiguration for the reason.
        builder.Property(entry => entry.Id).ValueGeneratedNever();

        builder.Property(entry => entry.Action).HasConversion<string>().HasMaxLength(20);
        builder.Property(entry => entry.FromStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(entry => entry.ToStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(entry => entry.Comment).HasMaxLength(Limits.TextMax);

        builder.HasOne<User>().WithMany().HasForeignKey(entry => entry.ChangedBy).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(entry => entry.FromTechnicianId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(entry => entry.ToTechnicianId).OnDelete(DeleteBehavior.Restrict);
    }
}
