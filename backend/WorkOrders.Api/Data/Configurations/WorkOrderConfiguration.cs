using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Data.Configurations;

public class WorkOrderConfiguration : IEntityTypeConfiguration<WorkOrder>
{
    public const string OneActivePerMachineIndex = "ux_work_orders_one_active_per_machine";

    public void Configure(EntityTypeBuilder<WorkOrder> builder)
    {
        builder.ToTable("work_orders", t =>
        {
            t.HasCheckConstraint("ck_work_orders_status",
                "status IN ('Pending', 'InProgress', 'Completed', 'Cancelled')");

            t.HasCheckConstraint("ck_work_orders_priority", "priority IN ('Low', 'Normal', 'High', 'Urgent')");
            t.HasCheckConstraint("ck_work_orders_unit_production_seconds", "unit_production_seconds > 0");
            t.HasCheckConstraint("ck_work_orders_scrap_quantity",
                "scrap_quantity >= 0 AND (scrap_quantity = 0 OR started_at IS NOT NULL)");

            t.HasCheckConstraint("ck_work_orders_target_quantity", "target_quantity > 0");

            // Hedef hiçbir koşulda aşılamaz.
            t.HasCheckConstraint("ck_work_orders_produced_quantity",
                "produced_quantity BETWEEN 0 AND target_quantity");

            // Tamamlanan iş ya hedefe ulaşmıştır ya da nedeni yazılarak eksik kapatılmıştır.
            t.HasCheckConstraint("ck_work_orders_completed_at_target",
                "(status = 'Completed') = (produced_quantity = target_quantity OR short_close_reason IS NOT NULL)");

            t.HasCheckConstraint("ck_work_orders_short_close",
                "short_close_reason IS NULL OR (btrim(short_close_reason) <> '' AND produced_quantity > 0)");

            // Tarihler ve üretim miktarı durumla çelişemez.
            t.HasCheckConstraint("ck_work_orders_lifecycle",
                """
                (status NOT IN ('InProgress', 'Completed') OR started_at IS NOT NULL)
                AND (produced_quantity = 0 OR started_at IS NOT NULL)
                AND (status = 'Completed') = (completed_at IS NOT NULL)
                AND (status = 'Cancelled') = (cancelled_at IS NOT NULL)
                """);
        });

        builder.Property(w => w.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(w => w.Priority).HasConversion<string>().HasMaxLength(20);
        builder.Property(w => w.Note).HasMaxLength(1000);
        builder.Property(w => w.ShortCloseReason).HasMaxLength(500);
        builder.Property(w => w.UnitProductionSeconds).HasPrecision(10, 2);
        builder.Property(w => w.CreatedAt).HasDefaultValueSql("now()");

        // Restrict: iş emri olan makine veya ürün silinemez, geçmiş kaybolmaz.
        builder.HasOne(w => w.Machine).WithMany().HasForeignKey(w => w.MachineId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(w => w.Product).WithMany().HasForeignKey(w => w.ProductId).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(w => w.AssignedTo).WithMany().HasForeignKey(w => w.AssignedToId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(w => w.CreatedBy).WithMany().HasForeignKey(w => w.CreatedById).OnDelete(DeleteBehavior.Restrict);

        // Yalnızca devam eden işleri kapsar: bir makinede en fazla bir tane olabilir.
        builder.HasIndex(w => w.MachineId, OneActivePerMachineIndex)
            .IsUnique()
            .HasFilter("status = 'InProgress'")
            .HasDatabaseName(OneActivePerMachineIndex);

        // Geciken işler yalnızca açık işler arasında aranır; biten milyonlarca iş index'e girmez.
        builder.HasIndex(w => w.DueDate).HasFilter("status IN ('Pending', 'InProgress')");
        // Üstteki yalnızca açık işlerdir (gecikenler); bu, bütün işlerde termin aralığı filtresi içindir.
        builder.HasIndex(w => w.DueDate, "ix_work_orders_due_date_all").HasDatabaseName("ix_work_orders_due_date_all");

        builder.HasIndex(w => w.CreatedAt);

        // Listeler filtrelenip en yeniden eskiye sıralanır; index'ler bu sıraya göredir.
        builder.HasIndex(w => new { w.Status, w.Id }).IsDescending(false, true);
        builder.HasIndex(w => new { w.MachineId, w.Id }).IsDescending(false, true);
        builder.HasIndex(w => new { w.ProductId, w.Id }).IsDescending(false, true);
        builder.HasIndex(w => new { w.AssignedToId, w.Id }).IsDescending(false, true).HasFilter("assigned_to_id IS NOT NULL");
        builder.HasIndex(w => new { w.CreatedById, w.Id }).IsDescending(false, true).HasFilter("created_by_id IS NOT NULL");
    }
}
