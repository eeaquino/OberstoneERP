using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Quality.ControlPlans.Entities;

public class ControlPlanConfiguration : IEntityTypeConfiguration<ControlPlan>
{
    public void Configure(EntityTypeBuilder<ControlPlan> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.Property(p => p.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(p => new { p.CompanyId, p.Code }).IsUnique();
        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Revision).HasMaxLength(20);
        builder.Property(p => p.PlanType).HasConversion<int>().HasDefaultValue(ControlPlanType.Production);
        builder.Property(p => p.Description).HasMaxLength(2000);
        builder.Property(p => p.IsActive).HasDefaultValue(true);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(p => p.Characteristics).WithOne(c => c.ControlPlan).HasForeignKey(c => c.ControlPlanId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ControlPlanCharacteristicConfiguration : IEntityTypeConfiguration<ControlPlanCharacteristic>
{
    public void Configure(EntityTypeBuilder<ControlPlanCharacteristic> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.Property(c => c.Description).IsRequired().HasMaxLength(500);
        builder.Property(c => c.Specification).HasMaxLength(500);
        builder.Property(c => c.LowerSpecLimit).HasColumnType("decimal(19,4)");
        builder.Property(c => c.UpperSpecLimit).HasColumnType("decimal(19,4)");
        builder.Property(c => c.TargetValue).HasColumnType("decimal(19,4)");
        builder.Property(c => c.MeasurementMethod).HasMaxLength(500);
        builder.Property(c => c.SampleFrequency).HasMaxLength(50);
        builder.Property(c => c.IsActive).HasDefaultValue(true);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.ControlPlan).WithMany(p => p.Characteristics).HasForeignKey(c => c.ControlPlanId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class SamplingRuleConfiguration : IEntityTypeConfiguration<SamplingRule>
{
    public void Configure(EntityTypeBuilder<SamplingRule> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.Property(r => r.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.Code }).IsUnique();
        builder.Property(r => r.Name).IsRequired().HasMaxLength(200);
        builder.Property(r => r.Standard).HasMaxLength(100);
        builder.Property(r => r.IsActive).HasDefaultValue(true);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
