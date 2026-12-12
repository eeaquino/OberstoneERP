using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Platform.Reporting.Entities;

public class ReportConfiguration : IEntityTypeConfiguration<Report>
{
    public void Configure(EntityTypeBuilder<Report> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.Property(r => r.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.Code }).IsUnique();
        builder.Property(r => r.Name).IsRequired().HasMaxLength(200);
        builder.Property(r => r.Description).HasMaxLength(1000);
        builder.Property(r => r.Category).HasConversion<int>().HasDefaultValue(ReportCategory.General);
        builder.Property(r => r.QueryDefinition).HasMaxLength(8000);
        builder.Property(r => r.ChartConfig).HasMaxLength(4000);
        builder.Property(r => r.IsActive).HasDefaultValue(true);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Parameters).WithOne(p => p.Report).HasForeignKey(p => p.ReportId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ReportParameterConfiguration : IEntityTypeConfiguration<ReportParameter>
{
    public void Configure(EntityTypeBuilder<ReportParameter> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.Property(p => p.Name).IsRequired().HasMaxLength(100);
        builder.Property(p => p.Label).IsRequired().HasMaxLength(200);
        builder.Property(p => p.DataType).HasConversion<int>().HasDefaultValue(ParameterDataType.String);
        builder.Property(p => p.DefaultValue).HasMaxLength(1000);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Report).WithMany(r => r.Parameters).HasForeignKey(p => p.ReportId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class DashboardConfiguration : IEntityTypeConfiguration<Dashboard>
{
    public void Configure(EntityTypeBuilder<Dashboard> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(d => d.CompanyId).IsRequired();
        builder.Property(d => d.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(d => new { d.CompanyId, d.Code }).IsUnique();
        builder.Property(d => d.Name).IsRequired().HasMaxLength(200);
        builder.Property(d => d.Description).HasMaxLength(1000);
        builder.Property(d => d.LayoutConfig).HasMaxLength(8000);
        builder.Property(d => d.IsActive).HasDefaultValue(true);
        builder.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class KpiMetricConfiguration : IEntityTypeConfiguration<KpiMetric>
{
    public void Configure(EntityTypeBuilder<KpiMetric> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(k => k.CompanyId).IsRequired();
        builder.Property(k => k.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(k => new { k.CompanyId, k.Code }).IsUnique();
        builder.Property(k => k.Name).IsRequired().HasMaxLength(200);
        builder.Property(k => k.Description).HasMaxLength(1000);
        builder.Property(k => k.QueryDefinition).HasMaxLength(4000);
        builder.Property(k => k.Format).HasMaxLength(100);
        builder.Property(k => k.TargetValue).HasColumnType("decimal(19,4)");
        builder.Property(k => k.WarningThreshold).HasColumnType("decimal(19,4)");
        builder.Property(k => k.CriticalThreshold).HasColumnType("decimal(19,4)");
        builder.Property(k => k.IsActive).HasDefaultValue(true);
        builder.HasOne(k => k.Company).WithMany().HasForeignKey(k => k.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
