using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Inventory.CycleCount.Entities;

/// <summary>
/// Entity type configurations for Inventory.CycleCount module.
/// </summary>
public class CycleCountPlanConfiguration : IEntityTypeConfiguration<CycleCountPlan>
{
    public void Configure(EntityTypeBuilder<CycleCountPlan> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.HasIndex(p => p.CompanyId);
        builder.Property(p => p.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(p => new { p.CompanyId, p.Code }).IsUnique();
        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Description).HasMaxLength(500);
        builder.Property(p => p.Approach).HasConversion<int>().HasDefaultValue(CycleCountApproach.ItemAbc);
        builder.Property(p => p.WarehouseId);
        builder.Property(p => p.SiteId);
        builder.Property(p => p.ItemGroupId);
        builder.Property(p => p.Frequency).HasConversion<int>().HasDefaultValue(CycleCountFrequency.Weekly);
        builder.Property(p => p.MaxCountPerSession).HasDefaultValue(50);
        builder.Property(p => p.TolerancePercent).HasColumnType("decimal(7,3)").HasDefaultValue(0m);
        builder.Property(p => p.ToleranceQuantity).HasColumnType("decimal(18,4)");
        builder.Property(p => p.IsActive).HasDefaultValue(true);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CycleCountPlanLineConfiguration : IEntityTypeConfiguration<CycleCountPlanLine>
{
    public void Configure(EntityTypeBuilder<CycleCountPlanLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CycleCountPlanId).IsRequired();
        builder.HasIndex(l => l.CycleCountPlanId);
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.AbcClass).HasConversion<int>();
        builder.Property(l => l.BinAbcClass).HasConversion<int>();
        builder.Property(l => l.CountIntervalDays).HasDefaultValue(90);
        builder.Property(l => l.CountPercentPerSession).HasColumnType("decimal(5,2)").HasDefaultValue(100m);
        builder.Property(l => l.Priority).HasDefaultValue(0);
        builder.Property(l => l.Description).HasMaxLength(500);
        builder.Property(l => l.IsActive).HasDefaultValue(true);
        builder.HasOne(l => l.CycleCountPlan).WithMany(p => p.PlanLines).HasForeignKey(l => l.CycleCountPlanId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CycleCountSessionConfiguration : IEntityTypeConfiguration<CycleCountSession>
{
    public void Configure(EntityTypeBuilder<CycleCountSession> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.CycleCountPlanId).IsRequired();
        builder.HasIndex(s => s.CycleCountPlanId);
        builder.Property(s => s.CompanyId).IsRequired();
        builder.HasIndex(s => s.CompanyId);
        builder.Property(s => s.SessionNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(s => new { s.CompanyId, s.SessionNumber }).IsUnique();
        builder.Property(s => s.Status).HasConversion<int>().HasDefaultValue(CycleCountSessionStatus.Draft);
        builder.Property(s => s.CreatedDate).IsRequired();
        builder.Property(s => s.ScheduledDate).IsRequired();
        builder.Property(s => s.WarehouseId).IsRequired();
        builder.HasIndex(s => s.WarehouseId);
        builder.Property(s => s.TotalVarianceValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.Notes).HasMaxLength(2000);
        builder.HasOne(s => s.CycleCountPlan).WithMany(p => p.Sessions).HasForeignKey(s => s.CycleCountPlanId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CycleCountSessionLineConfiguration : IEntityTypeConfiguration<CycleCountSessionLine>
{
    public void Configure(EntityTypeBuilder<CycleCountSessionLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CycleCountSessionId).IsRequired();
        builder.HasIndex(l => l.CycleCountSessionId);
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.Status).HasConversion<int>().HasDefaultValue(CycleCountLineStatus.Pending);
        builder.Property(l => l.StorageBinId);
        builder.HasIndex(l => l.StorageBinId);
        builder.Property(l => l.ItemId);
        builder.HasIndex(l => l.ItemId);
        builder.Property(l => l.WarehouseId).IsRequired();
        builder.Property(l => l.LotId);
        builder.Property(l => l.SerialId);
        builder.Property(l => l.SystemQuantity).HasColumnType("decimal(18,4)").HasDefaultValue(0m);
        builder.Property(l => l.SystemUnitCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.SystemValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.CountedQuantity1).HasColumnType("decimal(18,4)");
        builder.Property(l => l.CountedQuantity2).HasColumnType("decimal(18,4)");
        builder.Property(l => l.CountedQuantity3).HasColumnType("decimal(18,4)");
        builder.Property(l => l.FinalQuantity).HasColumnType("decimal(18,4)");
        builder.Property(l => l.FinalUnitCost).HasColumnType("decimal(19,4)");
        builder.Property(l => l.QuantityVariance).HasColumnType("decimal(18,4)");
        builder.Property(l => l.ValueVariance).HasColumnType("decimal(19,4)");
        builder.Property(l => l.VariancePercent).HasColumnType("decimal(7,3)");
        builder.Property(l => l.CountNotes).HasMaxLength(500);
        builder.Property(l => l.RecountReason).HasMaxLength(500);
        builder.Property(l => l.AdjustmentReason).HasMaxLength(200);
        builder.HasOne(l => l.CycleCountSession).WithMany(s => s.SessionLines).HasForeignKey(l => l.CycleCountSessionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.StorageBin).WithMany().HasForeignKey(l => l.StorageBinId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class PhysicalInventoryPlanConfiguration : IEntityTypeConfiguration<PhysicalInventoryPlan>
{
    public void Configure(EntityTypeBuilder<PhysicalInventoryPlan> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.HasIndex(p => p.CompanyId);
        builder.Property(p => p.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(p => new { p.CompanyId, p.Code }).IsUnique();
        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Description).HasMaxLength(500);
        builder.Property(p => p.WarehouseId).IsRequired();
        builder.Property(p => p.SiteId).IsRequired();
        builder.Property(p => p.InventoryType).HasConversion<int>().HasDefaultValue(PhysicalInventoryType.Full);
        builder.Property(p => p.ScheduledStartDate).IsRequired();
        builder.Property(p => p.ScheduledEndDate).IsRequired();
        builder.Property(p => p.Status).HasConversion<int>().HasDefaultValue(PhysicalInventoryStatus.Draft);
        builder.Property(p => p.TolerancePercent).HasColumnType("decimal(7,3)").HasDefaultValue(0m);
        builder.Property(p => p.IsActive).HasDefaultValue(true);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class PhysicalInventorySessionConfiguration : IEntityTypeConfiguration<PhysicalInventorySession>
{
    public void Configure(EntityTypeBuilder<PhysicalInventorySession> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.PhysicalInventoryPlanId).IsRequired();
        builder.HasIndex(s => s.PhysicalInventoryPlanId);
        builder.Property(s => s.CompanyId).IsRequired();
        builder.Property(s => s.SessionNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(s => new { s.CompanyId, s.SessionNumber }).IsUnique();
        builder.Property(s => s.Status).HasConversion<int>().HasDefaultValue(PhysicalInventorySessionStatus.Draft);
        builder.Property(s => s.CreatedDate).IsRequired();
        builder.Property(s => s.WarehouseId).IsRequired();
        builder.Property(s => s.StorageZoneId);
        builder.Property(s => s.TotalVarianceValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.Notes).HasMaxLength(2000);
        builder.HasOne(s => s.PhysicalInventoryPlan).WithMany(p => p.Sessions).HasForeignKey(s => s.PhysicalInventoryPlanId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class PhysicalInventoryLineConfiguration : IEntityTypeConfiguration<PhysicalInventoryLine>
{
    public void Configure(EntityTypeBuilder<PhysicalInventoryLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.PhysicalInventorySessionId).IsRequired();
        builder.HasIndex(l => l.PhysicalInventorySessionId);
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.TagNumber).HasMaxLength(50);
        builder.Property(l => l.Status).HasConversion<int>().HasDefaultValue(PhysicalInventoryLineStatus.Pending);
        builder.Property(l => l.ItemId);
        builder.Property(l => l.WarehouseId).IsRequired();
        builder.Property(l => l.StorageBinId);
        builder.Property(l => l.LotId);
        builder.Property(l => l.SerialId);
        builder.Property(l => l.SystemQuantity).HasColumnType("decimal(18,4)").HasDefaultValue(0m);
        builder.Property(l => l.SystemUnitCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.SystemValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.CountedQuantity).HasColumnType("decimal(18,4)");
        builder.Property(l => l.VerifiedQuantity).HasColumnType("decimal(18,4)");
        builder.Property(l => l.FinalQuantity).HasColumnType("decimal(18,4)");
        builder.Property(l => l.FinalUnitCost).HasColumnType("decimal(19,4)");
        builder.Property(l => l.QuantityVariance).HasColumnType("decimal(18,4)");
        builder.Property(l => l.ValueVariance).HasColumnType("decimal(19,4)");
        builder.Property(l => l.CountNotes).HasMaxLength(500);
        builder.Property(l => l.AdjustmentReason).HasMaxLength(200);
        builder.HasOne(l => l.PhysicalInventorySession).WithMany(s => s.Lines).HasForeignKey(l => l.PhysicalInventorySessionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
