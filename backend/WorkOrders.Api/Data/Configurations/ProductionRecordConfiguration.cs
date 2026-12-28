using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Data.Configurations;

public class ProductionRecordConfiguration : IEntityTypeConfiguration<ProductionRecord>
{
    public void Configure(EntityTypeBuilder<ProductionRecord> builder)
    {
        builder.ToTable("production_records", t =>
            t.HasCheckConstraint("ck_production_records_quantity", "quantity > 0"));

        builder.Property(r => r.RecordedAt).HasDefaultValueSql("now()");

        builder.HasOne(r => r.WorkOrder).WithMany().HasForeignKey(r => r.WorkOrderId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.RequestId).IsUnique().HasFilter("request_id IS NOT NULL");

        // İş emri detayında kayıtlar en yeniden eskiye gösterilir.
        builder.HasIndex(r => new { r.WorkOrderId, r.Id }).IsDescending(false, true);
    }
}
