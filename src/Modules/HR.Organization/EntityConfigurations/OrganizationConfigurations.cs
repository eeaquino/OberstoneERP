using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.HR.Organization.Entities;

public class OrganizationUnitConfiguration : IEntityTypeConfiguration<OrganizationUnit>
{
    public void Configure(EntityTypeBuilder<OrganizationUnit> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(u => u.CompanyId).IsRequired();
        builder.HasIndex(u => u.CompanyId);
        builder.Property(u => u.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(u => new { u.CompanyId, u.Code }).IsUnique();
        builder.Property(u => u.Name).IsRequired().HasMaxLength(200);
        builder.Property(u => u.UnitType).HasConversion<int>().HasDefaultValue(OrgUnitType.Department);
        builder.Property(u => u.Description).HasMaxLength(1000);
        builder.Property(u => u.IsActive).HasDefaultValue(true);
        builder.HasOne(u => u.Company).WithMany().HasForeignKey(u => u.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(u => u.ParentUnit).WithMany(u => u.ChildUnits).HasForeignKey(u => u.ParentUnitId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(u => u.Positions).WithOne(p => p.OrganizationUnit).HasForeignKey(p => p.OrganizationUnitId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class PositionConfiguration : IEntityTypeConfiguration<Position>
{
    public void Configure(EntityTypeBuilder<Position> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.HasIndex(p => p.CompanyId);
        builder.Property(p => p.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(p => new { p.CompanyId, p.Code }).IsUnique();
        builder.Property(p => p.Title).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Status).HasConversion<int>().HasDefaultValue(PositionStatus.Active);
        builder.Property(p => p.Description).HasMaxLength(1000);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.OrganizationUnit).WithMany(u => u.Positions).HasForeignKey(p => p.OrganizationUnitId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(p => p.JobGrade).WithMany(g => g.Positions).HasForeignKey(p => p.JobGradeId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class JobGradeConfiguration : IEntityTypeConfiguration<JobGrade>
{
    public void Configure(EntityTypeBuilder<JobGrade> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(g => g.CompanyId).IsRequired();
        builder.HasIndex(g => g.CompanyId);
        builder.Property(g => g.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(g => new { g.CompanyId, g.Code }).IsUnique();
        builder.Property(g => g.Name).IsRequired().HasMaxLength(200);
        builder.Property(g => g.SalaryRangeMin).HasColumnType("decimal(19,4)");
        builder.Property(g => g.SalaryRangeMid).HasColumnType("decimal(19,4)");
        builder.Property(g => g.SalaryRangeMax).HasColumnType("decimal(19,4)");
        builder.Property(g => g.IsActive).HasDefaultValue(true);
        builder.HasOne(g => g.Company).WithMany().HasForeignKey(g => g.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class HeadcountPlanConfiguration : IEntityTypeConfiguration<HeadcountPlan>
{
    public void Configure(EntityTypeBuilder<HeadcountPlan> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(h => h.CompanyId).IsRequired();
        builder.HasIndex(h => new { h.OrganizationUnitId, h.FiscalYearId }).IsUnique();
        builder.Property(h => h.PlannedCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(h => h.ActualCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(h => h.Notes).HasMaxLength(1000);
        builder.HasOne(h => h.Company).WithMany().HasForeignKey(h => h.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(h => h.OrganizationUnit).WithMany().HasForeignKey(h => h.OrganizationUnitId).OnDelete(DeleteBehavior.Restrict);
    }
}
