using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Manufacturing.Scheduling.Entities;

public class ProductionScheduleConfiguration : IEntityTypeConfiguration<ProductionSchedule>
{
    public void Configure(EntityTypeBuilder<ProductionSchedule> builder)
    {
        builder.ConfigureBaseEntity();
        builder.ToTable("ManufacturingSchedulingProductionSchedules");
        builder.Property(s => s.CompanyId).IsRequired();
        builder.Property(s => s.ScheduleNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(s => new { s.CompanyId, s.ScheduleNumber }).IsUnique();
        builder.Property(s => s.ScheduleType).HasConversion<int>().HasDefaultValue(ScheduleType.Forward);
        builder.Property(s => s.Status).HasConversion<int>().HasDefaultValue(ScheduleStatus.Draft);
        builder.Property(s => s.Notes).HasMaxLength(1000);
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(s => s.Lines).WithOne(l => l.ProductionSchedule).HasForeignKey(l => l.ProductionScheduleId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ScheduleLineConfiguration : IEntityTypeConfiguration<ScheduleLine>
{
    public void Configure(EntityTypeBuilder<ScheduleLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.PlannedHours).HasColumnType("decimal(10,2)").IsRequired();
        builder.Property(l => l.Status).HasConversion<int>().HasDefaultValue(ScheduleLineStatus.Scheduled);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.ProductionSchedule).WithMany(s => s.Lines).HasForeignKey(l => l.ProductionScheduleId).OnDelete(DeleteBehavior.Cascade);
    }
}
