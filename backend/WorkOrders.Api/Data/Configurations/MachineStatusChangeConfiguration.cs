using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Data.Configurations;

public class MachineStatusChangeConfiguration : IEntityTypeConfiguration<MachineStatusChange>
{
    public void Configure(EntityTypeBuilder<MachineStatusChange> builder)
    {
        builder.ToTable("machine_status_changes", t =>
        {
            t.HasCheckConstraint("ck_machine_status_changes_status", "status IN ('Active', 'Passive', 'Maintenance')");
            t.HasCheckConstraint("ck_machine_status_changes_category",
                """
                (status = 'Active') = (category IS NULL)
                AND category IN ('Breakdown', 'PlannedMaintenance', 'Setup', 'Material', 'NoStaff', 'OutOfUse', 'Other')
                """);
            t.HasCheckConstraint("ck_machine_status_changes_period", "ended_at IS NULL OR ended_at >= started_at");
        });

        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Category).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Reason).HasMaxLength(500);

        builder.HasOne<Machine>().WithMany(m => m.StatusChanges).HasForeignKey(c => c.MachineId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(c => new { c.MachineId, c.Id }).IsDescending(false, true);

        // Bir makinenin aynı anda tek bir güncel durumu olabilir.
        builder.HasIndex(c => c.MachineId, "ux_machine_status_changes_current")
            .IsUnique().HasFilter("ended_at IS NULL").HasDatabaseName("ux_machine_status_changes_current");
    }
}
