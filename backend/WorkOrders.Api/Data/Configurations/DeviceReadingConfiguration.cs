using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Data.Configurations;

public class DeviceReadingConfiguration : IEntityTypeConfiguration<DeviceReading>
{
    public void Configure(EntityTypeBuilder<DeviceReading> builder)
    {
        builder.ToTable("device_readings", t =>
        {
            t.HasCheckConstraint("ck_device_readings_state", "state IN (0, 1, 2)");
            t.HasCheckConstraint("ck_device_readings_counter", "counter >= 0");
        });

        // Aynı mesajın ikinci kez yazılmasını bu anahtar engeller.
        builder.HasKey(r => new { r.MachineId, r.At });
        builder.HasOne<Machine>().WithMany().HasForeignKey(r => r.MachineId).OnDelete(DeleteBehavior.Restrict);

        builder.Property(r => r.DeviceId).HasMaxLength(50);
        builder.Property(r => r.State).HasConversion<short>();
        builder.Property(r => r.FaultCode).HasMaxLength(20);

        // Eski ölçümleri silmek için. BRIN, zamanla artan veride normal index'in binde biri kadar yer tutar.
        builder.HasIndex(r => r.At).HasMethod("brin");
    }
}

public class MachineLiveConfiguration : IEntityTypeConfiguration<MachineLive>
{
    public void Configure(EntityTypeBuilder<MachineLive> builder)
    {
        builder.ToTable("machine_live");
        builder.HasKey(l => l.MachineId);
        builder.HasOne<Machine>().WithOne().HasForeignKey<MachineLive>(l => l.MachineId).OnDelete(DeleteBehavior.Restrict);
        builder.Property(l => l.State).HasConversion<short?>();
        builder.Property(l => l.FaultCode).HasMaxLength(20);
    }
}
