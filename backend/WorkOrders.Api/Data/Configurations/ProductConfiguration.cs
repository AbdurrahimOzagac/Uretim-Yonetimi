using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkOrders.Api.Common;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Data.Configurations;

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("products", t =>
        {
            t.HasCheckConstraint("ck_products_unit_production_seconds", "unit_production_seconds > 0");
            t.HasCheckConstraint("ck_products_unit", "unit IN ('Piece', 'Set', 'Package', 'Box')");
            t.HasCheckConstraint("ck_products_not_blank", "btrim(stock_code) <> '' AND btrim(name) <> ''");
        });

        builder.Property(p => p.StockCode).HasMaxLength(50);
        builder.Property(p => p.Name).HasMaxLength(200);
        builder.Property(p => p.Unit).HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.Description).HasMaxLength(1000);
        builder.Property(p => p.UnitProductionSeconds).HasPrecision(10, 2);
        builder.Property(p => p.CreatedAt).HasDefaultValueSql("now()");

        builder.Property(p => p.SearchText).HasComputedColumnSql(SearchText.ColumnSql("stock_code"), stored: true);

        builder.HasIndex(p => p.StockCode).IsUnique();
        builder.HasOne(p => p.Category).WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}
