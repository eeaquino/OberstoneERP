using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.HR.TimeAndAttendance.Entities;

public class TimeEntryConfiguration : IEntityTypeConfiguration<TimeEntry>
{
    public void Configure(EntityTypeBuilder<TimeEntry> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(e => e.CompanyId).IsRequired();
        builder.HasIndex(e => new { e.CompanyId, e.EmployeeId, e.ClockIn });
        builder.Property(e => e.HoursWorked).HasColumnType("decimal(7,2)");
        builder.Property(e => e.EntryType).HasConversion<int>().HasDefaultValue(TimeEntryType.Regular);
        builder.Property(e => e.Notes).HasMaxLength(500);
        builder.HasOne(e => e.Company).WithMany().HasForeignKey(e => e.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => new { r.CompanyId, r.EmployeeId, r.Date }).IsUnique();
        builder.Property(r => r.Status).HasConversion<int>();
        builder.Property(r => r.RegularHours).HasColumnType("decimal(7,2)");
        builder.Property(r => r.OvertimeHours).HasColumnType("decimal(7,2)");
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class LeaveTypeConfiguration : IEntityTypeConfiguration<LeaveType>
{
    public void Configure(EntityTypeBuilder<LeaveType> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.CompanyId).IsRequired();
        builder.HasIndex(t => t.CompanyId);
        builder.Property(t => t.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(t => new { t.CompanyId, t.Code }).IsUnique();
        builder.Property(t => t.Name).IsRequired().HasMaxLength(200);
        builder.Property(t => t.DefaultDaysPerYear).HasColumnType("decimal(7,2)").HasDefaultValue(0m);
        builder.Property(t => t.IsPaid).HasDefaultValue(true);
        builder.Property(t => t.RequiresApproval).HasDefaultValue(true);
        builder.Property(t => t.IsActive).HasDefaultValue(true);
        builder.HasOne(t => t.Company).WithMany().HasForeignKey(t => t.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class LeaveRequestConfiguration : IEntityTypeConfiguration<LeaveRequest>
{
    public void Configure(EntityTypeBuilder<LeaveRequest> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => new { r.CompanyId, r.EmployeeId });
        builder.Property(r => r.TotalDays).HasColumnType("decimal(7,2)").IsRequired();
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(LeaveRequestStatus.Pending);
        builder.Property(r => r.Reason).HasMaxLength(1000);
        builder.Property(r => r.RejectionReason).HasMaxLength(500);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.LeaveType).WithMany(t => t.LeaveRequests).HasForeignKey(r => r.LeaveTypeId).OnDelete(DeleteBehavior.Restrict);
    }
}
