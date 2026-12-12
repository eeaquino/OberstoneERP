using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Manufacturing.CapacityPlanning.Entities;

public class WorkCenterCapacityConfiguration : IEntityTypeConfiguration<WorkCenterCapacity>
{
    public void Configure(EntityTypeBuilder<WorkCenterCapacity> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.HasIndex(c => new { c.WorkCenterId, c.EffectiveDate }).IsUnique();
        builder.Property(c => c.AvailableHoursPerDay).HasColumnType("decimal(7,2)").IsRequired();
        builder.Property(c => c.EfficiencyFactor).HasColumnType("decimal(5,3)").HasDefaultValue(1.0m);
        builder.Property(c => c.UtilizationTarget).HasColumnType("decimal(5,3)").HasDefaultValue(0.85m);
        builder.Property(c => c.IsActive).HasDefaultValue(true);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CapacityLoadConfiguration : IEntityTypeConfiguration<CapacityLoad>
{
    public void Configure(EntityTypeBuilder<CapacityLoad> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.HasIndex(l => new { l.WorkCenterId, l.PeriodStart, l.PeriodEnd }).IsUnique();
        builder.Property(l => l.AvailableHours).HasColumnType("decimal(10,2)").HasDefaultValue(0m);
        builder.Property(l => l.PlannedHours).HasColumnType("decimal(10,2)").HasDefaultValue(0m);
        builder.Property(l => l.ActualHours).HasColumnType("decimal(10,2)").HasDefaultValue(0m);
        builder.Property(l => l.LoadPercentage).HasColumnType("decimal(6,2)").HasDefaultValue(0m);
        builder.Property(l => l.OverloadHours).HasColumnType("decimal(10,2)").HasDefaultValue(0m);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CapacityCalendarConfiguration : IEntityTypeConfiguration<CapacityCalendar>
{
    public void Configure(EntityTypeBuilder<CapacityCalendar> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.HasIndex(c => new { c.WorkCenterId, c.CalendarDate }).IsUnique();
        builder.Property(c => c.DayType).HasConversion<int>().HasDefaultValue(CalendarDayType.WorkingDay);
        builder.Property(c => c.WorkingHours).HasColumnType("decimal(5,2)").HasDefaultValue(8m);
        builder.Property(c => c.Description).HasMaxLength(200);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
