using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkOrders.Api.Common;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Data.Configurations;

public class MachineConfiguration : IEntityTypeConfiguration<Machine>
{
    public void Configure(EntityTypeBuilder<Machine> builder)
    {
        builder.ToTable("machines", t =>
        {
            t.HasCheckConstraint("ck_machines_status", "status IN ('Active', 'Passive', 'Maintenance')");
            t.HasCheckConstraint("ck_machines_type",
                "type IN ('Press', 'Cnc', 'Lathe', 'Milling', 'Welding', 'Assembly', 'Other')");
            t.HasCheckConstraint("ck_machines_not_blank", "btrim(code) <> '' AND btrim(name) <> ''");
        });

        builder.Property(m => m.Code).HasMaxLength(50);
        builder.Property(m => m.Name).HasMaxLength(200);
        builder.Property(m => m.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.Location).HasMaxLength(100);
        builder.Property(m => m.Model).HasMaxLength(200);
        builder.Property(m => m.SerialNumber).HasMaxLength(100);
        builder.Property(m => m.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.CreatedAt).HasDefaultValueSql("now()");

        builder.Property(m => m.SearchText).HasComputedColumnSql(SearchText.ColumnSql("code"), stored: true);

        builder.HasIndex(m => m.Code).IsUnique();
    }
}
