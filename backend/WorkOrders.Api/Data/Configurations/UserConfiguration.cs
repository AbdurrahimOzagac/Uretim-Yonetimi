using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkOrders.Api.Common;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Data.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users", t => t.HasCheckConstraint("ck_users_not_blank", "btrim(user_name) <> '' AND btrim(full_name) <> ''"));
        builder.Property(u => u.UserName).IsRequired().HasMaxLength(50);
        builder.Property(u => u.NormalizedUserName).IsRequired().HasMaxLength(50);
        builder.Property(u => u.FullName).HasMaxLength(100);
        builder.Property(u => u.CreatedAt).HasDefaultValueSql("now()");
        builder.Property(u => u.SearchText).HasComputedColumnSql(SearchText.ColumnSql("user_name", "full_name"), stored: true);

        // Aynı ada iki hesap açılmasını Identity'nin ön kontrolü değil, bu index kesin olarak engeller.
        builder.HasIndex(u => u.NormalizedUserName).IsUnique().HasDatabaseName("ix_users_normalized_user_name");
    }
}

public class RoleConfiguration : IEntityTypeConfiguration<IdentityRole<int>>
{
    public void Configure(EntityTypeBuilder<IdentityRole<int>> builder)
    {
        builder.ToTable("roles");
        builder.HasData(Enum.GetValues<Role>().Select(role => new IdentityRole<int>
        {
            Id = (int)role + 1,
            Name = role.ToString(),
            NormalizedName = role.ToString().ToUpperInvariant(),
            ConcurrencyStamp = role.ToString()
        }));
    }
}
