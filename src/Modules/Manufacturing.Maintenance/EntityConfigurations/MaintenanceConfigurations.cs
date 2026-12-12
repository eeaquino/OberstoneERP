using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Manufacturing.Maintenance.Entities;

public class EquipmentConfiguration : IEntityTypeConfiguration<Equipment>
{
    public void Configure(EntityTypeBuilder<Equipment> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(e => e.CompanyId).IsRequired();
        builder.Property(e => e.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(e => new { e.CompanyId, e.Code }).IsUnique();
        builder.Property(e => e.Name).IsRequired().HasMaxLength(200);
        builder.Property(e => e.SerialNumber).HasMaxLength(100);
        builder.Property(e => e.EquipmentType).HasConversion<int>().HasDefaultValue(EquipmentType.Machine);
        builder.Property(e => e.Status).HasConversion<int>().HasDefaultValue(EquipmentStatus.Active);
        builder.Property(e => e.Manufacturer).HasMaxLength(200);
        builder.Property(e => e.Model).HasMaxLength(100);
        builder.Property(e => e.IsActive).HasDefaultValue(true);
        builder.HasOne(e => e.Company).WithMany().HasForeignKey(e => e.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class MaintenancePlanConfiguration : IEntityTypeConfiguration<MaintenancePlan>
{
    public void Configure(EntityTypeBuilder<MaintenancePlan> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.Property(p => p.Code).IsRequired().HasMaxLength(50);
        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.MaintenanceType).HasConversion<int>().HasDefaultValue(MaintenanceType.Preventive);
        builder.Property(p => p.MeterUnit).HasMaxLength(20);
        builder.Property(p => p.Instructions).HasMaxLength(3000);
        builder.Property(p => p.EstimatedHours).HasColumnType("decimal(7,2)").HasDefaultValue(0m);
        builder.Property(p => p.IsActive).HasDefaultValue(true);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Equipment).WithMany().HasForeignKey(p => p.EquipmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(p => p.WorkOrders).WithOne(w => w.MaintenancePlan).HasForeignKey(w => w.MaintenancePlanId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class MaintenanceWorkOrderConfiguration : IEntityTypeConfiguration<MaintenanceWorkOrder>
{
    public void Configure(EntityTypeBuilder<MaintenanceWorkOrder> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(w => w.CompanyId).IsRequired();
        builder.Property(w => w.WorkOrderNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(w => new { w.CompanyId, w.WorkOrderNumber }).IsUnique();
        builder.Property(w => w.Status).HasConversion<int>().HasDefaultValue(MaintenanceWOStatus.Open);
        builder.Property(w => w.Priority).HasConversion<int>().HasDefaultValue(MaintenancePriority.Medium);
        builder.Property(w => w.ActualHours).HasColumnType("decimal(7,2)").HasDefaultValue(0m);
        builder.Property(w => w.EstimatedCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(w => w.ActualCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(w => w.Description).HasMaxLength(2000);
        builder.HasOne(w => w.Company).WithMany().HasForeignKey(w => w.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(w => w.Equipment).WithMany().HasForeignKey(w => w.EquipmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(w => w.MaintenancePlan).WithMany(p => p.WorkOrders).HasForeignKey(w => w.MaintenancePlanId).OnDelete(DeleteBehavior.SetNull);
    }
}
