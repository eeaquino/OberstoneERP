using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.HR.Common.Entities;

namespace OberstoneERP.Modules.HR.Common.EntityConfigurations;

public class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(d => d.CompanyId).IsRequired();
        builder.Property(d => d.SiteId);
        builder.Property(d => d.ParentDepartmentId);

        builder.Property(d => d.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(d => new { d.CompanyId, d.Code }).IsUnique();

        builder.Property(d => d.Name).IsRequired().HasMaxLength(200);
        builder.Property(d => d.Description).HasMaxLength(500);
        builder.Property(d => d.ManagerId);
        builder.Property(d => d.DefaultCostCenterId);
        builder.Property(d => d.Level).IsRequired().HasDefaultValue(0);
        builder.Property(d => d.HierarchyPath).HasMaxLength(500);
        builder.Property(d => d.IsActive).HasDefaultValue(true);
        builder.Property(d => d.SortOrder).HasDefaultValue(0);

        // ── Relationships ──
        builder.HasOne(d => d.Tenant).WithMany().HasForeignKey(d => d.TenantId);
        builder.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.Site).WithMany().HasForeignKey(d => d.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.ParentDepartment).WithMany(d => d.ChildDepartments)
            .HasForeignKey(d => d.ParentDepartmentId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class JobTitleConfiguration : IEntityTypeConfiguration<JobTitle>
{
    public void Configure(EntityTypeBuilder<JobTitle> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(j => j.CompanyId).IsRequired();
        builder.Property(j => j.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(j => new { j.CompanyId, j.Code }).IsUnique();

        builder.Property(j => j.Name).IsRequired().HasMaxLength(200);
        builder.Property(j => j.Description).HasMaxLength(500);
        builder.Property(j => j.Grade).HasMaxLength(50);
        builder.Property(j => j.IsActive).HasDefaultValue(true);
        builder.Property(j => j.SortOrder).HasDefaultValue(0);

        // ── Relationships ──
        builder.HasOne(j => j.Tenant).WithMany().HasForeignKey(j => j.TenantId);
        builder.HasOne(j => j.Company).WithMany().HasForeignKey(j => j.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
