using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkOrders.Api.Common;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Data.Configurations;

public class DefinitionConfiguration : IEntityTypeConfiguration<MachineType>, IEntityTypeConfiguration<ProductCategory>
{
    public void Configure(EntityTypeBuilder<MachineType> builder) => Configure(builder, "machine_types");
    public void Configure(EntityTypeBuilder<ProductCategory> builder) => Configure(builder, "product_categories");

    private static void Configure<T>(EntityTypeBuilder<T> builder, string table) where T : Definition
    {
        builder.ToTable(table, t => t.HasCheckConstraint($"ck_{table}_not_blank", "btrim(name) <> ''"));
        builder.Property(d => d.Name).HasMaxLength(100);
        builder.Property(d => d.NameKey).HasComputedColumnSql(SearchText.FoldSql("name"), stored: true);
        builder.HasIndex(d => d.NameKey).IsUnique();
    }
}
