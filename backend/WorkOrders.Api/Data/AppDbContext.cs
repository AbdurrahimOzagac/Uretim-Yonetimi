using Microsoft.EntityFrameworkCore;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Data;

/// <summary>C# sınıfları ile PostgreSQL tabloları arasındaki köprü.</summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Machine> Machines => Set<Machine>();
    public DbSet<MachineStatusChange> MachineStatusChanges => Set<MachineStatusChange>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<ProductionRecord> ProductionRecords => Set<ProductionRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Data/Configurations altındaki tablo kurallarını otomatik bulur.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
