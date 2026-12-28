using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Data.Configurations;

// Anahtarlar günle başlar: raporlar her zaman tarih aralığı okur.
// Yabancı anahtar yoktur; satırlar yalnızca zaten doğrulanmış kayıtlardan üretilir.
public class SummaryConfiguration :
    IEntityTypeConfiguration<ProductionDaily>, IEntityTypeConfiguration<ScrapDaily>, IEntityTypeConfiguration<MachineTimeDaily>,
    IEntityTypeConfiguration<Shift>, IEntityTypeConfiguration<FactorySettings>
{
    public void Configure(EntityTypeBuilder<ProductionDaily> builder)
    {
        builder.ToTable("production_daily");
        builder.HasKey(p => new { p.Day, p.Shift, p.MachineId, p.ProductId, p.UserId });
        builder.Property(p => p.IdealSeconds).HasPrecision(20, 2);
    }

    public void Configure(EntityTypeBuilder<ScrapDaily> builder)
    {
        builder.ToTable("scrap_daily");
        builder.HasKey(s => new { s.Day, s.Shift, s.MachineId, s.Reason });
        builder.Property(s => s.Reason).HasConversion<string>().HasMaxLength(20);
    }

    public void Configure(EntityTypeBuilder<MachineTimeDaily> builder)
    {
        builder.ToTable("machine_time_daily");
        builder.HasKey(m => new { m.Day, m.Shift, m.MachineId, m.Kind });
        builder.Property(m => m.Kind).HasMaxLength(20);
    }

    public void Configure(EntityTypeBuilder<Shift> builder)
    {
        builder.ToTable("shifts");
        builder.HasKey(s => s.No);
        builder.Property(s => s.No).ValueGeneratedNever();
        builder.Property(s => s.Name).HasMaxLength(50);
    }

    public void Configure(EntityTypeBuilder<FactorySettings> builder)
    {
        builder.ToTable("factory_settings", t => t.HasCheckConstraint("ck_factory_settings_single", "id = 1"));
        builder.Property(f => f.Id).ValueGeneratedNever();
        builder.Property(f => f.TimeZone).HasMaxLength(100);
    }
}
