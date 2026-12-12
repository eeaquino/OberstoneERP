using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Manufacturing.Common.Entities;

namespace OberstoneERP.Modules.Manufacturing.Common.EntityConfigurations;

public class ResourceConfiguration : IEntityTypeConfiguration<Resource>
{
    public void Configure(EntityTypeBuilder<Resource> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(r => r.CompanyId).IsRequired();
        builder.Property(r => r.SiteId);
        builder.Property(r => r.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.TenantId, r.CompanyId, r.Code }).IsUnique();
        builder.Property(r => r.Name).IsRequired().HasMaxLength(200);
        builder.Property(r => r.Description).HasMaxLength(500);
        builder.Property(r => r.ResourceType).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(r => r.PrimaryResourceGroupId);
        builder.Property(r => r.CapacityUom).IsRequired().HasMaxLength(20);
        builder.Property(r => r.DailyCapacity).HasColumnType("decimal(18,4)");
        builder.Property(r => r.EfficiencyFactor).HasColumnType("decimal(5,3)").HasDefaultValue(1.0m);
        builder.Property(r => r.UtilizationTarget).HasColumnType("decimal(5,3)").HasDefaultValue(0.85m);
        builder.Property(r => r.HourlyCostRate).HasColumnType("decimal(18,6)");
        builder.Property(r => r.ConcurrentOperations).HasDefaultValue(1);
        builder.Property(r => r.IsActive).HasDefaultValue(true);
        builder.Property(r => r.SortOrder).HasDefaultValue(0);

        builder.Ignore(r => r.Tenant);
        builder.Ignore(r => r.Company);
        builder.Ignore(r => r.Site);
        builder.HasOne(r => r.PrimaryResourceGroup).WithMany(rg => rg.Resources)
            .HasForeignKey(r => r.PrimaryResourceGroupId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class ResourceGroupConfiguration : IEntityTypeConfiguration<ResourceGroup>
{
    public void Configure(EntityTypeBuilder<ResourceGroup> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(rg => rg.CompanyId).IsRequired();
        builder.Property(rg => rg.SiteId);
        builder.Property(rg => rg.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(rg => new { rg.TenantId, rg.CompanyId, rg.Code }).IsUnique();
        builder.Property(rg => rg.Name).IsRequired().HasMaxLength(200);
        builder.Property(rg => rg.Description).HasMaxLength(500);
        builder.Property(rg => rg.DefaultCapacityUom).HasMaxLength(20).HasDefaultValue("HOUR");
        builder.Property(rg => rg.AllowsParallelScheduling).HasDefaultValue(true);
        builder.Property(rg => rg.IsActive).HasDefaultValue(true);
        builder.Property(rg => rg.SortOrder).HasDefaultValue(0);

        builder.Ignore(rg => rg.Tenant);
        builder.Ignore(rg => rg.Company);
        builder.Ignore(rg => rg.Site);
    }
}

public class ResourceGroupAssignmentConfiguration : IEntityTypeConfiguration<ResourceGroupAssignment>
{
    public void Configure(EntityTypeBuilder<ResourceGroupAssignment> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(rga => rga.ResourceId).IsRequired();
        builder.Property(rga => rga.ResourceGroupId).IsRequired();
        builder.HasIndex(rga => new { rga.ResourceId, rga.ResourceGroupId }).IsUnique();
        builder.HasIndex(rga => new { rga.ResourceGroupId, rga.ResourceId });
        builder.Property(rga => rga.Priority).HasDefaultValue(0);
        builder.Property(rga => rga.IsPreferred).HasDefaultValue(false);

        builder.Ignore(rga => rga.Tenant);
        builder.HasOne(rga => rga.Resource).WithMany(r => r.ResourceGroupAssignments)
            .HasForeignKey(rga => rga.ResourceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(rga => rga.ResourceGroup).WithMany(rg => rg.ResourceGroupAssignments)
            .HasForeignKey(rga => rga.ResourceGroupId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class CapabilityConfiguration : IEntityTypeConfiguration<Capability>
{
    public void Configure(EntityTypeBuilder<Capability> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(c => c.CompanyId).IsRequired();
        builder.Property(c => c.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => new { c.TenantId, c.CompanyId, c.Code }).IsUnique();
        builder.Property(c => c.Name).IsRequired().HasMaxLength(200);
        builder.Property(c => c.Description).HasMaxLength(500);
        builder.Property(c => c.Uom).HasMaxLength(20);
        builder.Property(c => c.IsActive).HasDefaultValue(true);
        builder.Property(c => c.SortOrder).HasDefaultValue(0);

        builder.Ignore(c => c.Tenant);
        builder.Ignore(c => c.Company);
    }
}

public class OperationMasterConfiguration : IEntityTypeConfiguration<OperationMaster>
{
    public void Configure(EntityTypeBuilder<OperationMaster> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(om => om.CompanyId).IsRequired();
        builder.Property(om => om.SiteId);
        builder.Property(om => om.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(om => new { om.TenantId, om.CompanyId, om.Code }).IsUnique();
        builder.Property(om => om.Name).IsRequired().HasMaxLength(200);
        builder.Property(om => om.Description).HasMaxLength(500);
        builder.Property(om => om.DefaultSetupTimeHours).HasColumnType("decimal(10,6)").HasDefaultValue(0m);
        builder.Property(om => om.DefaultRunTimePerUnitHours).HasColumnType("decimal(10,6)").HasDefaultValue(0m);
        builder.Property(om => om.DefaultFixedRunTimeHours).HasColumnType("decimal(10,6)").HasDefaultValue(0m);
        builder.Property(om => om.DefaultQueueTimeHours).HasColumnType("decimal(8,4)").HasDefaultValue(0m);
        builder.Property(om => om.DefaultWaitTimeHours).HasColumnType("decimal(8,4)").HasDefaultValue(0m);
        builder.Property(om => om.DefaultMoveTimeHours).HasColumnType("decimal(8,4)").HasDefaultValue(0m);
        builder.Property(om => om.DefaultMinimumCrewSize).HasDefaultValue(1);
        builder.Property(om => om.DefaultWorkInstructions).HasMaxLength(4000);
        builder.Property(om => om.DefaultWorkCenterId);
        builder.Property(om => om.RunRateUom).HasMaxLength(20);
        builder.Property(om => om.IsActive).HasDefaultValue(true);
        builder.Property(om => om.SortOrder).HasDefaultValue(0);

        builder.Ignore(om => om.Tenant);
        builder.Ignore(om => om.Company);
        builder.Ignore(om => om.Site);
        builder.HasOne(om => om.DefaultWorkCenter).WithMany()
            .HasForeignKey(om => om.DefaultWorkCenterId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class ResourceCapabilityConfiguration : IEntityTypeConfiguration<ResourceCapability>
{
    public void Configure(EntityTypeBuilder<ResourceCapability> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(rc => rc.ResourceId).IsRequired();
        builder.Property(rc => rc.CapabilityId).IsRequired();
        builder.HasIndex(rc => new { rc.ResourceId, rc.CapabilityId }).IsUnique();
        builder.Property(rc => rc.Priority).IsRequired().HasDefaultValue(0);
        builder.HasIndex(rc => new { rc.CapabilityId, rc.Priority });
        builder.Property(rc => rc.ProficiencyLevel).HasColumnType("decimal(5,3)");
        builder.Property(rc => rc.CapabilityValue).HasColumnType("decimal(18,4)");

        builder.Ignore(rc => rc.Tenant);
        builder.HasOne(rc => rc.Resource).WithMany(r => r.ResourceCapabilities)
            .HasForeignKey(rc => rc.ResourceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(rc => rc.Capability).WithMany(c => c.ResourceCapabilities)
            .HasForeignKey(rc => rc.CapabilityId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class WorkCenterConfiguration : IEntityTypeConfiguration<WorkCenter>
{
    public void Configure(EntityTypeBuilder<WorkCenter> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(wc => wc.CompanyId).IsRequired();
        builder.Property(wc => wc.SiteId);
        builder.Property(wc => wc.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(wc => new { wc.TenantId, wc.CompanyId, wc.Code }).IsUnique();
        builder.Property(wc => wc.Name).IsRequired().HasMaxLength(200);
        builder.Property(wc => wc.Description).HasMaxLength(500);
        builder.Property(wc => wc.PrimaryResourceGroupId);
        builder.Property(wc => wc.Location).HasMaxLength(200);
        builder.Property(wc => wc.DefaultQueueTimeHours).HasColumnType("decimal(8,4)").HasDefaultValue(0m);
        builder.Property(wc => wc.DefaultWaitTimeHours).HasColumnType("decimal(8,4)").HasDefaultValue(0m);
        builder.Property(wc => wc.DefaultMoveTimeHours).HasColumnType("decimal(8,4)").HasDefaultValue(0m);
        builder.Property(wc => wc.IsActive).HasDefaultValue(true);
        builder.Property(wc => wc.SortOrder).HasDefaultValue(0);

        builder.Ignore(wc => wc.Tenant);
        builder.Ignore(wc => wc.Company);
        builder.Ignore(wc => wc.Site);
        builder.HasOne(wc => wc.PrimaryResourceGroup).WithMany()
            .HasForeignKey(wc => wc.PrimaryResourceGroupId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class ManufacturingCalendarConfiguration : IEntityTypeConfiguration<ManufacturingCalendar>
{
    public void Configure(EntityTypeBuilder<ManufacturingCalendar> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(mc => mc.CompanyId).IsRequired();
        builder.Property(mc => mc.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(mc => new { mc.TenantId, mc.CompanyId, mc.Code }).IsUnique();
        builder.Property(mc => mc.Name).IsRequired().HasMaxLength(200);
        builder.Property(mc => mc.Description).HasMaxLength(500);
        builder.Property(mc => mc.IsActive).HasDefaultValue(true);

        builder.Ignore(mc => mc.Tenant);
        builder.Ignore(mc => mc.Company);
    }
}

public class ShiftConfiguration : IEntityTypeConfiguration<Shift>
{
    public void Configure(EntityTypeBuilder<Shift> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(s => s.ManufacturingCalendarId).IsRequired();
        builder.Property(s => s.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(s => new { s.ManufacturingCalendarId, s.Code }).IsUnique();
        builder.Property(s => s.Name).IsRequired().HasMaxLength(200);
        builder.Property(s => s.BreakDurationMinutes).HasDefaultValue(0);
        builder.Property(s => s.NetWorkingMinutes).IsRequired();
        builder.Property(s => s.DaysOfWeek).IsRequired().HasMaxLength(50).HasDefaultValue("1,2,3,4,5");
        builder.Property(s => s.IsActive).HasDefaultValue(true);
        builder.Property(s => s.SortOrder).HasDefaultValue(0);

        builder.Ignore(s => s.Tenant);
        builder.HasOne(s => s.ManufacturingCalendar).WithMany(mc => mc.Shifts)
            .HasForeignKey(s => s.ManufacturingCalendarId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class CalendarExceptionConfiguration : IEntityTypeConfiguration<CalendarException>
{
    public void Configure(EntityTypeBuilder<CalendarException> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(ce => ce.ManufacturingCalendarId).IsRequired();
        builder.Property(ce => ce.ExceptionDate).IsRequired();
        builder.HasIndex(ce => new { ce.ManufacturingCalendarId, ce.ExceptionDate }).IsUnique();
        builder.Property(ce => ce.ExceptionType).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(ce => ce.Description).HasMaxLength(500);
        builder.Property(ce => ce.CapacityFactor).HasColumnType("decimal(5,3)").HasDefaultValue(0m);

        builder.Ignore(ce => ce.Tenant);
        builder.HasOne(ce => ce.ManufacturingCalendar).WithMany(mc => mc.CalendarExceptions)
            .HasForeignKey(ce => ce.ManufacturingCalendarId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ResourceCalendarAssignmentConfiguration : IEntityTypeConfiguration<ResourceCalendarAssignment>
{
    public void Configure(EntityTypeBuilder<ResourceCalendarAssignment> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(rca => rca.ManufacturingCalendarId).IsRequired();
        builder.Property(rca => rca.TargetType).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(rca => rca.TargetId).IsRequired();
        builder.Property(rca => rca.EffectiveFrom).IsRequired();
        builder.Property(rca => rca.EffectiveTo);
        builder.Property(rca => rca.Priority).HasDefaultValue(0);
        builder.HasIndex(rca => new { rca.TenantId, rca.TargetType, rca.TargetId, rca.Priority, rca.EffectiveFrom });

        builder.Ignore(rca => rca.Tenant);
        builder.HasOne(rca => rca.ManufacturingCalendar).WithMany(mc => mc.ResourceCalendarAssignments)
            .HasForeignKey(rca => rca.ManufacturingCalendarId).OnDelete(DeleteBehavior.Cascade);
    }
}
