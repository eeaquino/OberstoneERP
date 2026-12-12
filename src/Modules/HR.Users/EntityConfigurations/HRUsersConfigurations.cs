using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.HR.Users.Entities;

namespace OberstoneERP.Modules.HR.Users.EntityConfigurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(u => u.Username).IsRequired().HasMaxLength(100);
        builder.HasIndex(u => new { u.TenantId, u.Username }).IsUnique();

        builder.Property(u => u.Email).IsRequired().HasMaxLength(256);
        builder.HasIndex(u => new { u.TenantId, u.Email }).IsUnique();

        builder.Property(u => u.PasswordHash).IsRequired().HasMaxLength(500);
        builder.Property(u => u.EmployeeId);
        builder.HasIndex(u => u.EmployeeId).IsUnique().HasFilter(null); // One user per employee at most

        builder.Property(u => u.WindowsSid).HasMaxLength(200);
        builder.HasIndex(u => u.WindowsSid).IsUnique().HasFilter(null); // One ERP user per Windows identity

        builder.Property(u => u.IsActive).HasDefaultValue(true);
        builder.Property(u => u.IsLocked).HasDefaultValue(false);
        builder.Property(u => u.LastLoginAt);
        builder.Property(u => u.FailedLoginAttempts).HasDefaultValue(0);
        builder.Property(u => u.LockoutEnd);
        builder.Property(u => u.RequirePasswordChange).HasDefaultValue(true);
        builder.Property(u => u.Locale).HasMaxLength(10);
        builder.Property(u => u.TimeZoneId).HasMaxLength(50);

        // ── Relationships ──
        builder.HasOne(u => u.Tenant).WithMany().HasForeignKey(u => u.TenantId);
        // User → Employee (one-way optional: User may reference Employee, not the reverse)
        builder.HasOne(u => u.Employee).WithMany().HasForeignKey(u => u.EmployeeId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(r => r.Name).IsRequired().HasMaxLength(100);
        builder.HasIndex(r => new { r.TenantId, r.Name }).IsUnique();

        builder.Property(r => r.Description).HasMaxLength(500);
        builder.Property(r => r.IsActive).HasDefaultValue(true);
        builder.Property(r => r.IsSystemRole).HasDefaultValue(false);
        builder.Property(r => r.SortOrder).HasDefaultValue(0);

        // ── Relationships ──
        builder.HasOne(r => r.Tenant).WithMany().HasForeignKey(r => r.TenantId);
    }
}

public class UserRoleAssignmentConfiguration : IEntityTypeConfiguration<UserRoleAssignment>
{
    public void Configure(EntityTypeBuilder<UserRoleAssignment> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(a => a.UserId).IsRequired();
        builder.Property(a => a.RoleId).IsRequired();
        builder.HasIndex(a => new { a.UserId, a.RoleId }).IsUnique();

        builder.Property(a => a.GrantedBy);
        builder.Property(a => a.ExpiresAt);

        // ── Relationships ──
        builder.HasOne(a => a.Tenant).WithMany().HasForeignKey(a => a.TenantId);
        builder.HasOne(a => a.User).WithMany(u => u.RoleAssignments)
            .HasForeignKey(a => a.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(a => a.Role).WithMany(r => r.UserAssignments)
            .HasForeignKey(a => a.RoleId).OnDelete(DeleteBehavior.Restrict);
    }
}
