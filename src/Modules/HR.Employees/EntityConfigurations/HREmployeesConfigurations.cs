using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.HR.Employees.Entities;

namespace OberstoneERP.Modules.HR.Employees.EntityConfigurations;

public class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(e => e.CompanyId).IsRequired();
        builder.Property(e => e.SiteId);

        builder.Property(e => e.EmployeeNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(e => new { e.CompanyId, e.EmployeeNumber }).IsUnique();

        builder.Property(e => e.FirstName).IsRequired().HasMaxLength(100);
        builder.Property(e => e.LastName).IsRequired().HasMaxLength(100);
        builder.Property(e => e.MiddleName).HasMaxLength(100);
        builder.Property(e => e.PreferredName).HasMaxLength(100);
        builder.Property(e => e.DateOfBirth);
        builder.Property(e => e.Gender).HasConversion<int>().HasDefaultValue(Gender.NotSpecified);
        builder.Property(e => e.Email).HasMaxLength(256);
        builder.Property(e => e.Phone).HasMaxLength(50);
        builder.Property(e => e.Mobile).HasMaxLength(50);
        builder.Property(e => e.HireDate).IsRequired();
        builder.Property(e => e.TerminationDate);
        builder.Property(e => e.DepartmentId);
        builder.Property(e => e.JobTitleId);
        builder.Property(e => e.ManagerId);
        builder.Property(e => e.EmploymentType).HasConversion<int>().IsRequired();
        builder.Property(e => e.EmploymentStatus).HasConversion<int>().HasDefaultValue(EmploymentStatus.Active);
        builder.Property(e => e.IsActive).HasDefaultValue(true);

        // ── Relationships ──
        builder.HasOne(e => e.Tenant).WithMany().HasForeignKey(e => e.TenantId);
        builder.HasOne(e => e.Company).WithMany().HasForeignKey(e => e.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.Site).WithMany().HasForeignKey(e => e.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.Department).WithMany().HasForeignKey(e => e.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.JobTitle).WithMany().HasForeignKey(e => e.JobTitleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.Manager).WithMany(e => e.Subordinates)
            .HasForeignKey(e => e.ManagerId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class EmployeeCostCenterAssignmentConfiguration : IEntityTypeConfiguration<EmployeeCostCenterAssignment>
{
    public void Configure(EntityTypeBuilder<EmployeeCostCenterAssignment> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(a => a.CompanyId).IsRequired();
        builder.Property(a => a.EmployeeId).IsRequired();
        builder.Property(a => a.CostCenterId).IsRequired();
        builder.Property(a => a.AllocationPercentage).HasColumnType("decimal(5,2)").HasDefaultValue(100m);
        builder.Property(a => a.ValidFrom).IsRequired();
        builder.Property(a => a.ValidTo);
        builder.Property(a => a.IsActive).HasDefaultValue(true);

        builder.HasIndex(a => new { a.EmployeeId, a.CostCenterId, a.ValidFrom }).IsUnique();

        // ── Relationships ──
        builder.HasOne(a => a.Tenant).WithMany().HasForeignKey(a => a.TenantId);
        builder.HasOne(a => a.Company).WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Employee).WithMany(e => e.CostCenterAssignments)
            .HasForeignKey(a => a.EmployeeId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(a => a.CostCenter).WithMany().HasForeignKey(a => a.CostCenterId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class DepartmentCostCenterAssignmentConfiguration : IEntityTypeConfiguration<DepartmentCostCenterAssignment>
{
    public void Configure(EntityTypeBuilder<DepartmentCostCenterAssignment> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(a => a.CompanyId).IsRequired();
        builder.Property(a => a.DepartmentId).IsRequired();
        builder.Property(a => a.CostCenterId).IsRequired();
        builder.Property(a => a.AllocationPercentage).HasColumnType("decimal(5,2)").HasDefaultValue(100m);
        builder.Property(a => a.ValidFrom).IsRequired();
        builder.Property(a => a.ValidTo);
        builder.Property(a => a.IsActive).HasDefaultValue(true);

        builder.HasIndex(a => new { a.DepartmentId, a.CostCenterId, a.ValidFrom }).IsUnique();

        // ── Relationships ──
        builder.HasOne(a => a.Tenant).WithMany().HasForeignKey(a => a.TenantId);
        builder.HasOne(a => a.Company).WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Department).WithMany().HasForeignKey(a => a.DepartmentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(a => a.CostCenter).WithMany().HasForeignKey(a => a.CostCenterId).OnDelete(DeleteBehavior.Restrict);
    }
}
