using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.HR.Performance.Entities;

public class PerformanceReviewConfiguration : IEntityTypeConfiguration<PerformanceReview>
{
    public void Configure(EntityTypeBuilder<PerformanceReview> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => new { r.CompanyId, r.EmployeeId });
        builder.Property(r => r.ReviewType).HasConversion<int>().HasDefaultValue(ReviewType.Annual);
        builder.Property(r => r.OverallRating).HasColumnType("decimal(5,2)");
        builder.Property(r => r.Strengths).HasMaxLength(3000);
        builder.Property(r => r.Improvements).HasMaxLength(3000);
        builder.Property(r => r.EmployeeComments).HasMaxLength(3000);
        builder.Property(r => r.ReviewerComments).HasMaxLength(3000);
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(ReviewStatus.InProgress);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Goals).WithOne(g => g.PerformanceReview).HasForeignKey(g => g.PerformanceReviewId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class GoalConfiguration : IEntityTypeConfiguration<Goal>
{
    public void Configure(EntityTypeBuilder<Goal> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(g => g.CompanyId).IsRequired();
        builder.HasIndex(g => new { g.CompanyId, g.EmployeeId });
        builder.Property(g => g.Title).IsRequired().HasMaxLength(200);
        builder.Property(g => g.Description).HasMaxLength(2000);
        builder.Property(g => g.TargetValue).HasColumnType("decimal(19,4)");
        builder.Property(g => g.ActualValue).HasColumnType("decimal(19,4)");
        builder.Property(g => g.Weight).HasConversion<int>();
        builder.Property(g => g.Status).HasConversion<int>().HasDefaultValue(GoalStatus.NotStarted);
        builder.HasOne(g => g.Company).WithMany().HasForeignKey(g => g.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(g => g.PerformanceReview).WithMany(r => r.Goals).HasForeignKey(g => g.PerformanceReviewId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class KPIConfiguration : IEntityTypeConfiguration<KPI>
{
    public void Configure(EntityTypeBuilder<KPI> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(k => k.CompanyId).IsRequired();
        builder.HasIndex(k => k.CompanyId);
        builder.Property(k => k.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(k => new { k.CompanyId, k.Code }).IsUnique();
        builder.Property(k => k.Name).IsRequired().HasMaxLength(200);
        builder.Property(k => k.Description).HasMaxLength(1000);
        builder.Property(k => k.Unit).HasMaxLength(50);
        builder.Property(k => k.TargetValue).HasColumnType("decimal(19,4)");
        builder.Property(k => k.MinimumValue).HasColumnType("decimal(19,4)");
        builder.Property(k => k.MaximumValue).HasColumnType("decimal(19,4)");
        builder.Property(k => k.IsActive).HasDefaultValue(true);
        builder.HasOne(k => k.Company).WithMany().HasForeignKey(k => k.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
