using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Quality.NonConformance.Entities;
using NcrEntity = OberstoneERP.Modules.Quality.NonConformance.Entities.NonConformance;

namespace OberstoneERP.Modules.Quality.NonConformance.EntityConfigurations;

public class NonConformanceConfiguration : IEntityTypeConfiguration<NcrEntity>
{
    public void Configure(EntityTypeBuilder<NcrEntity> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(n => n.CompanyId).IsRequired();
        builder.Property(n => n.SiteId);
        builder.Property(n => n.NcrNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(n => new { n.CompanyId, n.NcrNumber }).IsUnique();
        builder.Property(n => n.QualityInspectionResultId);
        builder.Property(n => n.SourceType).IsRequired().HasConversion<string>().HasMaxLength(25);
        builder.Property(n => n.SourceId);
        builder.Property(n => n.ItemId);
        builder.Property(n => n.LotSerialId);
        builder.Property(n => n.Quantity).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(n => n.Severity).IsRequired().HasConversion<string>().HasMaxLength(10);
        builder.Property(n => n.DefectCode).HasMaxLength(50);
        builder.Property(n => n.Description).IsRequired().HasMaxLength(2000);
        builder.Property(n => n.DetectedBy);
        builder.Property(n => n.DetectedAt).IsRequired();
        builder.Property(n => n.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.HasOne(n => n.Tenant).WithMany().HasForeignKey(n => n.TenantId);
        builder.HasOne(n => n.Company).WithMany().HasForeignKey(n => n.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(n => n.Site).WithMany().HasForeignKey(n => n.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(n => n.QualityInspectionResult).WithMany()
            .HasForeignKey(n => n.QualityInspectionResultId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class NonConformanceDispositionConfiguration : IEntityTypeConfiguration<NonConformanceDisposition>
{
    public void Configure(EntityTypeBuilder<NonConformanceDisposition> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(d => d.NonConformanceId).IsRequired();
        builder.Property(d => d.DispositionType).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.DispositionedBy);
        builder.Property(d => d.DispositionedAt);
        builder.Property(d => d.ReworkWorkOrderId);
        builder.Property(d => d.Instructions).HasMaxLength(4000);
        builder.Property(d => d.ApprovedBy);
        builder.Property(d => d.ApprovedAt);
        builder.Property(d => d.IsFinal).HasDefaultValue(false);
        builder.HasOne(d => d.Tenant).WithMany().HasForeignKey(d => d.TenantId);
        builder.HasOne(d => d.NonConformance).WithMany(n => n.Dispositions)
            .HasForeignKey(d => d.NonConformanceId).OnDelete(DeleteBehavior.Cascade);
    }
}
