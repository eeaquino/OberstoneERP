using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Quality.Common.Entities;

namespace OberstoneERP.Modules.Quality.Common.EntityConfigurations;

public class QualityTestDefinitionConfiguration : IEntityTypeConfiguration<QualityTestDefinition>
{
    public void Configure(EntityTypeBuilder<QualityTestDefinition> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.CompanyId).IsRequired();
        builder.Property(t => t.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(t => new { t.CompanyId, t.Code }).IsUnique();
        builder.Property(t => t.Name).IsRequired().HasMaxLength(200);
        builder.Property(t => t.Description).HasMaxLength(500);
        builder.Property(t => t.TestType).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(t => t.UnitOfMeasure).HasMaxLength(20);
        builder.Property(t => t.MinimumValue).HasColumnType("decimal(18,6)");
        builder.Property(t => t.MaximumValue).HasColumnType("decimal(18,6)");
        builder.Property(t => t.TargetValue).HasColumnType("decimal(18,6)");
        builder.Property(t => t.DecimalPlaces).HasDefaultValue(2);
        builder.Property(t => t.IsActive).HasDefaultValue(true);
        builder.HasOne(t => t.Tenant).WithMany().HasForeignKey(t => t.TenantId);
        builder.HasOne(t => t.Company).WithMany().HasForeignKey(t => t.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class QualityTestOptionConfiguration : IEntityTypeConfiguration<QualityTestOption>
{
    public void Configure(EntityTypeBuilder<QualityTestOption> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(o => o.QualityTestDefinitionId).IsRequired();
        builder.Property(o => o.Sequence).IsRequired();
        builder.HasIndex(o => new { o.QualityTestDefinitionId, o.Sequence }).IsUnique();
        builder.Property(o => o.Value).IsRequired().HasMaxLength(100);
        builder.Property(o => o.Label).IsRequired().HasMaxLength(200);
        builder.Property(o => o.IsDefault).HasDefaultValue(false);
        builder.HasOne(o => o.Tenant).WithMany().HasForeignKey(o => o.TenantId);
        builder.HasOne(o => o.QualityTestDefinition).WithMany(t => t.Options)
            .HasForeignKey(o => o.QualityTestDefinitionId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class QualityInspectionPlanConfiguration : IEntityTypeConfiguration<QualityInspectionPlan>
{
    public void Configure(EntityTypeBuilder<QualityInspectionPlan> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.Property(p => p.Code).IsRequired().HasMaxLength(50);
        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Description).HasMaxLength(500);
        builder.Property(p => p.InspectionType).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.Version).IsRequired().HasMaxLength(20).HasDefaultValue("1.0");
        builder.HasIndex(p => new { p.CompanyId, p.Code, p.Version }).IsUnique();
        builder.Property(p => p.Status).IsRequired().HasConversion<string>().HasMaxLength(15);
        builder.Property(p => p.RevisionDate).IsRequired();
        builder.Property(p => p.RevisionNotes).HasMaxLength(1000);
        builder.Property(p => p.IsActive).HasDefaultValue(true);
        builder.HasOne(p => p.Tenant).WithMany().HasForeignKey(p => p.TenantId);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class QualityInspectionPlanTestConfiguration : IEntityTypeConfiguration<QualityInspectionPlanTest>
{
    public void Configure(EntityTypeBuilder<QualityInspectionPlanTest> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(pt => pt.QualityInspectionPlanId).IsRequired();
        builder.Property(pt => pt.QualityTestDefinitionId).IsRequired();
        builder.Property(pt => pt.Sequence).IsRequired();
        builder.HasIndex(pt => new { pt.QualityInspectionPlanId, pt.Sequence }).IsUnique();
        builder.Property(pt => pt.SampleSize).HasColumnType("decimal(18,6)").HasDefaultValue(1m);
        builder.Property(pt => pt.SampleType).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(pt => pt.AqlCritical).HasColumnType("decimal(8,4)");
        builder.Property(pt => pt.AqlMajor).HasColumnType("decimal(8,4)");
        builder.Property(pt => pt.AqlMinor).HasColumnType("decimal(8,4)");
        builder.Property(pt => pt.IsMandatory).HasDefaultValue(true);
        builder.HasOne(pt => pt.Tenant).WithMany().HasForeignKey(pt => pt.TenantId);
        builder.HasOne(pt => pt.QualityInspectionPlan).WithMany(p => p.PlanTests)
            .HasForeignKey(pt => pt.QualityInspectionPlanId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(pt => pt.QualityTestDefinition).WithMany()
            .HasForeignKey(pt => pt.QualityTestDefinitionId).OnDelete(DeleteBehavior.Restrict);
    }
}
