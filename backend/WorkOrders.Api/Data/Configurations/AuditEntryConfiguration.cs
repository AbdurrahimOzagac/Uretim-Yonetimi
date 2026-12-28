using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WorkOrders.Api.Entities;

namespace WorkOrders.Api.Data.Configurations;

public class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("audit_entries");
        builder.Property(a => a.UserName).HasMaxLength(100);
        builder.Property(a => a.Action).HasConversion<string>().HasMaxLength(30);
        builder.Property(a => a.Subject).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.SubjectLabel).HasMaxLength(200);
        builder.Property(a => a.Changes).HasColumnType("jsonb");

        builder.HasIndex(a => new { a.UserId, a.Id }).IsDescending(false, true);
        builder.HasIndex(a => new { a.Subject, a.Id }).IsDescending(false, true);
        builder.HasIndex(a => a.At);
    }
}
