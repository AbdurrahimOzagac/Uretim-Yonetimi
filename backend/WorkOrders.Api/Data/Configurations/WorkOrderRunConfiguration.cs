using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Data.Configurations;

public class WorkOrderRunConfiguration : IEntityTypeConfiguration<WorkOrderRun>
{
    public void Configure(EntityTypeBuilder<WorkOrderRun> builder)
    {
        builder.ToTable("work_order_runs", t =>
        {
            t.HasCheckConstraint("ck_work_order_runs_period", "ended_at >= started_at");
            t.HasCheckConstraint("ck_work_order_runs_end_reason",
                """
                (ended_at IS NULL) = (end_reason IS NULL)
                AND end_reason IN ('Paused', 'Fault', 'MachineStopped', 'Completed', 'ShortClosed', 'Cancelled')
                """);
        });
        builder.Property(r => r.EndReason).HasConversion<string>().HasMaxLength(20);

        builder.HasOne<WorkOrder>().WithMany().HasForeignKey(r => r.WorkOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Machine>().WithMany().HasForeignKey(r => r.MachineId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => new { r.WorkOrderId, r.Id });
        builder.HasIndex(r => new { r.MachineId, r.StartedAt });

        // Bir makinede aynı anda tek bir açık çalışma aralığı olabilir.
        builder.HasIndex(r => r.MachineId, "ux_work_order_runs_open")
            .IsUnique().HasFilter("ended_at IS NULL").HasDatabaseName("ux_work_order_runs_open");
    }
}
