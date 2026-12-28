using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Data.Configurations;

public class ProductionRecordConfiguration : IEntityTypeConfiguration<ProductionRecord>
{
    public void Configure(EntityTypeBuilder<ProductionRecord> builder)
    {
        builder.ToTable("production_records", t =>
        {
            t.HasCheckConstraint("ck_production_records_quantity",
                "quantity >= 0 AND scrap_quantity >= 0 AND (quantity > 0 OR scrap_quantity > 0)");
            t.HasCheckConstraint("ck_production_records_scrap_reason",
                """
                (scrap_quantity = 0) = (scrap_reason IS NULL)
                AND scrap_reason IN ('Material', 'MachineFault', 'Setup', 'OperatorError', 'OutOfTolerance', 'Other')
                """);
        });

        builder.Property(r => r.ScrapReason).HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.OperatorName).HasMaxLength(100);
        builder.Property(r => r.RecordedAt).HasDefaultValueSql("now()");

        builder.HasOne(r => r.WorkOrder).WithMany().HasForeignKey(r => r.WorkOrderId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.RequestId).IsUnique().HasFilter("request_id IS NOT NULL");

        // İş emri detayında kayıtlar en yeniden eskiye gösterilir.
        builder.HasIndex(r => new { r.WorkOrderId, r.Id }).IsDescending(false, true);

        // Tarih aralığı raporu: gereken bütün sütunlar index'te olduğu için tabloya gidilmez.
        builder.HasIndex(r => r.RecordedAt)
            .HasFilter("voided_at IS NULL")
            .IncludeProperties(r => new { r.Quantity, r.ScrapQuantity, r.ScrapReason });
    }
}
