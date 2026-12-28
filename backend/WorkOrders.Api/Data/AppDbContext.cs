using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Data;

/// <summary>C# sınıfları ile PostgreSQL tabloları arasındaki köprü.</summary>
public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<User, IdentityRole<int>, int>(options), IDataProtectionKeyContext
{
    public DbSet<Machine> Machines => Set<Machine>();
    public DbSet<MachineStatusChange> MachineStatusChanges => Set<MachineStatusChange>();
    public DbSet<MachineType> MachineTypes => Set<MachineType>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<ProductionRecord> ProductionRecords => Set<ProductionRecord>();
    public DbSet<WorkOrderRun> WorkOrderRuns => Set<WorkOrderRun>();
    public DbSet<ProductionDaily> ProductionDaily => Set<ProductionDaily>();
    public DbSet<ScrapDaily> ScrapDaily => Set<ScrapDaily>();
    public DbSet<MachineTimeDaily> MachineTimeDaily => Set<MachineTimeDaily>();
    public DbSet<DeviceReading> DeviceReadings => Set<DeviceReading>();
    public DbSet<MachineLive> MachineLive => Set<MachineLive>();
    public DbSet<Shift> Shifts => Set<Shift>();
    public DbSet<FactorySettings> FactorySettings => Set<FactorySettings>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    /// <summary>Oturum çerezlerini imzalayan anahtarlar. Burada durduğu için konteyner yenilenince oturumlar kapanmaz.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Data/Configurations altındaki tablo kurallarını otomatik bulur.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Identity'nin kendi tabloları da diğerleri gibi adlandırılır.
        modelBuilder.Entity<IdentityUserRole<int>>().ToTable("user_roles");
        modelBuilder.Entity<IdentityUserClaim<int>>().ToTable("user_claims");
        modelBuilder.Entity<IdentityUserLogin<int>>().ToTable("user_logins");
        modelBuilder.Entity<IdentityUserToken<int>>().ToTable("user_tokens");
        modelBuilder.Entity<IdentityRoleClaim<int>>().ToTable("role_claims");
        modelBuilder.Entity<DataProtectionKey>().ToTable("data_protection_keys");
    }
}
