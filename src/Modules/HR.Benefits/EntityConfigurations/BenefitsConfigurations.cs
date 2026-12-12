using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.HR.Benefits.Entities;

public class BenefitPlanConfiguration : IEntityTypeConfiguration<BenefitPlan>
{
    public void Configure(EntityTypeBuilder<BenefitPlan> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.HasIndex(p => p.CompanyId);
        builder.Property(p => p.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(p => new { p.CompanyId, p.Code }).IsUnique();
        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.PlanType).HasConversion<int>();
        builder.Property(p => p.Description).HasMaxLength(1000);
        builder.Property(p => p.EmployerContribution).HasColumnType("decimal(19,4)");
        builder.Property(p => p.EmployeeContribution).HasColumnType("decimal(19,4)");
        builder.Property(p => p.ProviderName).HasMaxLength(200);
        builder.Property(p => p.IsActive).HasDefaultValue(true);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(p => p.Enrollments).WithOne(e => e.BenefitPlan).HasForeignKey(e => e.BenefitPlanId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class BenefitEnrollmentConfiguration : IEntityTypeConfiguration<BenefitEnrollment>
{
    public void Configure(EntityTypeBuilder<BenefitEnrollment> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(e => e.CompanyId).IsRequired();
        builder.HasIndex(e => e.CompanyId);
        builder.Property(e => e.Status).HasConversion<int>().HasDefaultValue(EnrollmentStatus.Active);
        builder.Property(e => e.Notes).HasMaxLength(1000);
        builder.HasOne(e => e.Company).WithMany().HasForeignKey(e => e.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.BenefitPlan).WithMany(p => p.Enrollments).HasForeignKey(e => e.BenefitPlanId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(e => e.Claims).WithOne(c => c.BenefitEnrollment).HasForeignKey(c => c.BenefitEnrollmentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class BenefitClaimConfiguration : IEntityTypeConfiguration<BenefitClaim>
{
    public void Configure(EntityTypeBuilder<BenefitClaim> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.HasIndex(c => c.CompanyId);
        builder.Property(c => c.ClaimAmount).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(c => c.ApprovedAmount).HasColumnType("decimal(19,4)");
        builder.Property(c => c.Status).HasConversion<int>().HasDefaultValue(ClaimStatus.Submitted);
        builder.Property(c => c.Description).HasMaxLength(1000);
        builder.Property(c => c.RejectionReason).HasMaxLength(500);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.BenefitEnrollment).WithMany(e => e.Claims).HasForeignKey(c => c.BenefitEnrollmentId).OnDelete(DeleteBehavior.Cascade);
    }
}
