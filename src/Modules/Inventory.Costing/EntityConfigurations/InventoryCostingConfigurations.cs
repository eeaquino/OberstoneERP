using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Inventory.Costing.Entities;

/// <summary>
/// Entity type configurations for Inventory.Costing module.
/// </summary>
public class InventoryCostLayerConfiguration : IEntityTypeConfiguration<InventoryCostLayer>
{
    public void Configure(EntityTypeBuilder<InventoryCostLayer> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.HasIndex(l => l.CompanyId);
        builder.Property(l => l.ItemId).IsRequired();
        builder.HasIndex(l => l.ItemId);
        builder.Property(l => l.WarehouseId).IsRequired();
        builder.HasIndex(l => l.WarehouseId);
        builder.Property(l => l.ReceiptTransactionId).IsRequired();
        builder.Property(l => l.OriginalQuantity).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(l => l.RemainingQuantity).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(l => l.UnitCost).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(l => l.TotalCost).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(l => l.RemainingCost).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(l => l.CostingMethod).HasConversion<int>().IsRequired();
        builder.Property(l => l.LayerDate).IsRequired();
        builder.Property(l => l.LotId);
        builder.Property(l => l.SerialId);
        builder.HasIndex(l => new { l.ItemId, l.WarehouseId, l.IsClosed, l.LayerDate });
    }
}

public class StandardCostVersionConfiguration : IEntityTypeConfiguration<StandardCostVersion>
{
    public void Configure(EntityTypeBuilder<StandardCostVersion> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(v => v.CompanyId).IsRequired();
        builder.HasIndex(v => v.CompanyId);
        builder.Property(v => v.ItemId).IsRequired();
        builder.HasIndex(v => v.ItemId);
        builder.Property(v => v.VersionCode).IsRequired().HasMaxLength(50);
        builder.HasIndex(v => new { v.ItemId, v.VersionCode }).IsUnique();
        builder.Property(v => v.Description).HasMaxLength(500);
        builder.Property(v => v.VersionType).HasConversion<int>().HasDefaultValue(CostVersionType.Current);
        builder.Property(v => v.MaterialCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(v => v.LaborCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(v => v.OverheadCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(v => v.SubcontractCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(v => v.FreightCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(v => v.OtherCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(v => v.TotalCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(v => v.EffectiveDate).IsRequired();
        builder.Property(v => v.Status).HasConversion<int>().HasDefaultValue(CostVersionStatus.Draft);
        builder.Property(v => v.Notes).HasMaxLength(2000);
        builder.Property(v => v.CurrencyId);
        builder.Property(v => v.PolicyVersion);
        builder.Property(v => v.PartSourceVersion);
    }
}

public class CostAdjustmentConfiguration : IEntityTypeConfiguration<CostAdjustment>
{
    public void Configure(EntityTypeBuilder<CostAdjustment> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(a => a.CompanyId).IsRequired();
        builder.HasIndex(a => a.CompanyId);
        builder.Property(a => a.ItemId).IsRequired();
        builder.HasIndex(a => a.ItemId);
        builder.Property(a => a.WarehouseId);
        builder.Property(a => a.CostAdjustmentTypeId).IsRequired();
        builder.HasIndex(a => a.CostAdjustmentTypeId);
        builder.Property(a => a.AdjustmentNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(a => new { a.CompanyId, a.AdjustmentNumber }).IsUnique();
        builder.Property(a => a.AdjustmentDate).IsRequired();
        builder.Property(a => a.Reference).HasMaxLength(100);
        builder.Property(a => a.Quantity).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(a => a.PreviousUnitCost).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(a => a.NewUnitCost).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(a => a.AdjustmentValue).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(a => a.Reason).HasMaxLength(500);
        builder.HasOne(a => a.CostAdjustmentType).WithMany().HasForeignKey(a => a.CostAdjustmentTypeId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CostAdjustmentTypeConfiguration : IEntityTypeConfiguration<CostAdjustmentType>
{
    public void Configure(EntityTypeBuilder<CostAdjustmentType> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.CompanyId).IsRequired();
        builder.HasIndex(t => t.CompanyId);
        builder.Property(t => t.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(t => new { t.CompanyId, t.Code }).IsUnique();
        builder.Property(t => t.Name).IsRequired().HasMaxLength(200);
        builder.Property(t => t.Description).HasMaxLength(500);
        builder.Property(t => t.Direction).HasConversion<int>().HasDefaultValue(AdjustmentDirection.Decrease);
        builder.Property(t => t.DefaultOffsetAccountId).IsRequired();
        builder.Property(t => t.RequiresApproval).HasDefaultValue(true);
        builder.Property(t => t.RequiresReason).HasDefaultValue(true);
        builder.Property(t => t.ArchiveReason).HasMaxLength(500);
        builder.Property(t => t.AllowPhysicalInventory).HasDefaultValue(true);
        builder.Property(t => t.AllowCycleCount).HasDefaultValue(true);
        builder.Property(t => t.AllowManualAdjustment).HasDefaultValue(true);
        builder.Property(t => t.IsActive).HasDefaultValue(true);
        builder.Property(t => t.SortOrder).HasDefaultValue(0);
    }
}

public class InventoryValueSnapshotConfiguration : IEntityTypeConfiguration<InventoryValueSnapshot>
{
    public void Configure(EntityTypeBuilder<InventoryValueSnapshot> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.CompanyId).IsRequired();
        builder.HasIndex(s => s.CompanyId);
        builder.Property(s => s.ItemId).IsRequired();
        builder.HasIndex(s => s.ItemId);
        builder.Property(s => s.WarehouseId).IsRequired();
        builder.Property(s => s.FiscalPeriodId).IsRequired();
        builder.HasIndex(s => s.FiscalPeriodId);
        builder.Property(s => s.SnapshotDate).IsRequired();
        builder.Property(s => s.QuantityOnHand).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(s => s.UnitCost).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(s => s.TotalValue).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(s => s.CostingMethod).HasConversion<int>().IsRequired();
        builder.HasIndex(s => new { s.ItemId, s.WarehouseId, s.FiscalPeriodId }).IsUnique();
    }
}
