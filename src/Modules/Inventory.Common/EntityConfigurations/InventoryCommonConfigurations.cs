using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Inventory.Common.Entities;

/// <summary>
/// Entity type configurations for Inventory.Common module entities.
/// </summary>
public class WarehouseConfiguration : IEntityTypeConfiguration<Warehouse>
{
    public void Configure(EntityTypeBuilder<Warehouse> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(w => w.CompanyId).IsRequired();
        builder.HasIndex(w => w.CompanyId);
        builder.Property(w => w.SiteId).IsRequired();
        builder.HasIndex(w => w.SiteId);
        builder.Property(w => w.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(w => new { w.CompanyId, w.Code }).IsUnique();
        builder.Property(w => w.Name).IsRequired().HasMaxLength(200);
        builder.Property(w => w.Description).HasMaxLength(500);
        builder.Property(w => w.WarehouseType).HasConversion<int>().HasDefaultValue(WarehouseType.Standard);
        builder.Property(w => w.DefaultPutawayStrategy).HasConversion<int>().HasDefaultValue(PutawayStrategy.None);
        builder.Property(w => w.DefaultPickStrategy).HasConversion<int>().HasDefaultValue(PickStrategy.FIFO);
        builder.Property(w => w.IsActive).HasDefaultValue(true);
        builder.Property(w => w.SortOrder).HasDefaultValue(0);
        builder.HasOne(w => w.Company).WithMany().HasForeignKey(w => w.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(w => w.Site).WithMany().HasForeignKey(w => w.SiteId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class StorageZoneConfiguration : IEntityTypeConfiguration<StorageZone>
{
    public void Configure(EntityTypeBuilder<StorageZone> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(z => z.CompanyId).IsRequired();
        builder.HasIndex(z => z.CompanyId);
        builder.Property(z => z.WarehouseId).IsRequired();
        builder.HasIndex(z => z.WarehouseId);
        builder.Property(z => z.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(z => new { z.WarehouseId, z.Code }).IsUnique();
        builder.Property(z => z.Name).IsRequired().HasMaxLength(200);
        builder.Property(z => z.Description).HasMaxLength(500);
        builder.Property(z => z.ZoneType).HasConversion<int>().HasDefaultValue(StorageZoneType.Bulk);
        builder.Property(z => z.MaxWeightCapacity).HasColumnType("decimal(12,3)");
        builder.Property(z => z.MaxVolumeCapacity).HasColumnType("decimal(12,3)");
        builder.Property(z => z.TemperatureZone).HasMaxLength(50);
        builder.Property(z => z.HazardClass).HasMaxLength(50);
        builder.Property(z => z.IsActive).HasDefaultValue(true);
        builder.Property(z => z.SortOrder).HasDefaultValue(0);
        builder.HasOne(z => z.Company).WithMany().HasForeignKey(z => z.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(z => z.Warehouse).WithMany().HasForeignKey(z => z.WarehouseId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class StorageLocationConfiguration : IEntityTypeConfiguration<StorageLocation>
{
    public void Configure(EntityTypeBuilder<StorageLocation> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.HasIndex(l => l.CompanyId);
        builder.Property(l => l.WarehouseId).IsRequired();
        builder.HasIndex(l => l.WarehouseId);
        builder.Property(l => l.StorageZoneId);
        builder.Property(l => l.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(l => new { l.WarehouseId, l.Code }).IsUnique();
        builder.Property(l => l.Name).HasMaxLength(200);
        builder.Property(l => l.LocationType).HasConversion<int>().HasDefaultValue(StorageLocationType.Floor);
        builder.Property(l => l.Aisle).HasMaxLength(20);
        builder.Property(l => l.Rack).HasMaxLength(20);
        builder.Property(l => l.MaxWeightCapacity).HasColumnType("decimal(12,3)");
        builder.Property(l => l.MaxVolumeCapacity).HasColumnType("decimal(12,3)");
        builder.Property(l => l.IsActive).HasDefaultValue(true);
        builder.Property(l => l.SortOrder).HasDefaultValue(0);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.Warehouse).WithMany(w => w.StorageLocations).HasForeignKey(l => l.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.StorageZone).WithMany(z => z.StorageLocations).HasForeignKey(l => l.StorageZoneId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class StorageBinConfiguration : IEntityTypeConfiguration<StorageBin>
{
    public void Configure(EntityTypeBuilder<StorageBin> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(b => b.CompanyId).IsRequired();
        builder.HasIndex(b => b.CompanyId);
        builder.Property(b => b.WarehouseId).IsRequired();
        builder.HasIndex(b => b.WarehouseId);
        builder.Property(b => b.StorageLocationId).IsRequired();
        builder.HasIndex(b => b.StorageLocationId);
        builder.Property(b => b.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(b => new { b.WarehouseId, b.Code }).IsUnique();
        builder.Property(b => b.Name).HasMaxLength(200);
        builder.Property(b => b.BinType).HasConversion<int>().HasDefaultValue(StorageBinType.Standard);
        builder.Property(b => b.MaxWeightCapacity).HasColumnType("decimal(12,3)");
        builder.Property(b => b.MaxVolumeCapacity).HasColumnType("decimal(12,3)");
        builder.Property(b => b.MaxItemQuantity).HasColumnType("decimal(18,4)");
        builder.Property(b => b.VerificationStatus).HasConversion<int>().HasDefaultValue(BinVerificationStatus.Unverified);
        builder.Property(b => b.AbcClass).HasConversion<int>().HasDefaultValue(BinAbcClass.C);
        builder.Property(b => b.IsActive).HasDefaultValue(true);
        builder.Property(b => b.SortOrder).HasDefaultValue(0);
        builder.HasOne(b => b.Company).WithMany().HasForeignKey(b => b.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.Warehouse).WithMany().HasForeignKey(b => b.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.StorageLocation).WithMany(l => l.StorageBins).HasForeignKey(b => b.StorageLocationId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class UnitOfMeasureConfiguration : IEntityTypeConfiguration<UnitOfMeasure>
{
    public void Configure(EntityTypeBuilder<UnitOfMeasure> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(u => u.Code).IsRequired().HasMaxLength(20);
        builder.HasIndex(u => new { u.TenantId, u.Code }).IsUnique();
        builder.Property(u => u.Name).IsRequired().HasMaxLength(100);
        builder.Property(u => u.Symbol).HasMaxLength(10);
        builder.Property(u => u.UomClass).HasConversion<int>().HasDefaultValue(UomClass.Quantity);
        builder.Property(u => u.DecimalPlaces).HasDefaultValue(2);
        builder.Property(u => u.IsActive).HasDefaultValue(true);
        builder.Property(u => u.SortOrder).HasDefaultValue(0);
    }
}

public class UnitOfMeasureConversionConfiguration : IEntityTypeConfiguration<UnitOfMeasureConversion>
{
    public void Configure(EntityTypeBuilder<UnitOfMeasureConversion> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.BaseUomId).IsRequired();
        builder.HasIndex(c => c.BaseUomId);
        builder.Property(c => c.TargetUomId).IsRequired();
        builder.HasIndex(c => new { c.BaseUomId, c.TargetUomId, c.ItemId }).IsUnique();
        builder.Property(c => c.ConversionFactor).HasColumnType("decimal(18,6)").IsRequired();
        builder.Property(c => c.Description).HasMaxLength(200);
        builder.Property(c => c.IsActive).HasDefaultValue(true);
        builder.HasOne(c => c.BaseUom).WithMany(u => u.BaseConversions).HasForeignKey(c => c.BaseUomId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.TargetUom).WithMany(u => u.TargetConversions).HasForeignKey(c => c.TargetUomId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class InventoryTransactionTypeConfiguration : IEntityTypeConfiguration<InventoryTransactionType>
{
    public void Configure(EntityTypeBuilder<InventoryTransactionType> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(t => new { t.TenantId, t.Code }).IsUnique();
        builder.Property(t => t.Name).IsRequired().HasMaxLength(200);
        builder.Property(t => t.Description).HasMaxLength(500);
        builder.Property(t => t.Direction).HasConversion<int>().IsRequired();
        builder.Property(t => t.Category).HasConversion<int>().HasDefaultValue(TransactionCategory.Adjustment);
        builder.Property(t => t.NumberSequenceCode).HasMaxLength(50);
        builder.Property(t => t.IsActive).HasDefaultValue(true);
        builder.Property(t => t.SortOrder).HasDefaultValue(0);
    }
}

public class InventoryBalanceConfiguration : IEntityTypeConfiguration<InventoryBalance>
{
    public void Configure(EntityTypeBuilder<InventoryBalance> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(b => b.CompanyId).IsRequired();
        builder.HasIndex(b => b.CompanyId);
        builder.Property(b => b.ItemId).IsRequired();
        builder.HasIndex(b => b.ItemId);
        builder.Property(b => b.WarehouseId).IsRequired();
        builder.HasIndex(b => b.WarehouseId);
        builder.Property(b => b.StorageLocationId);
        builder.Property(b => b.StorageBinId);
        builder.Property(b => b.LotId);
        builder.Property(b => b.SerialId);
        builder.Property(b => b.Status).HasConversion<int>().HasDefaultValue(InventoryStatus.Available);
        builder.Property(b => b.QuantityOnHand).HasColumnType("decimal(18,4)").HasDefaultValue(0m);
        builder.Property(b => b.QuantityReserved).HasColumnType("decimal(18,4)").HasDefaultValue(0m);
        builder.Property(b => b.QuantityOnOrder).HasColumnType("decimal(18,4)").HasDefaultValue(0m);
        builder.Property(b => b.QuantityAvailable).HasColumnType("decimal(18,4)").HasDefaultValue(0m);
        builder.Property(b => b.UnitCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(b => b.InventoryValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(b => b.LastUpdatedAt).IsRequired();
        // Composite unique index for inventory granularity
        builder.HasIndex(b => new { b.CompanyId, b.ItemId, b.WarehouseId, b.StorageBinId, b.LotId, b.SerialId, b.Status }).IsUnique();
        builder.HasOne(b => b.Company).WithMany().HasForeignKey(b => b.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.Warehouse).WithMany().HasForeignKey(b => b.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.StorageLocation).WithMany().HasForeignKey(b => b.StorageLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.StorageBin).WithMany().HasForeignKey(b => b.StorageBinId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class InventoryTransactionConfiguration : IEntityTypeConfiguration<InventoryTransaction>
{
    public void Configure(EntityTypeBuilder<InventoryTransaction> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.CompanyId).IsRequired();
        builder.HasIndex(t => t.CompanyId);
        builder.Property(t => t.TransactionTypeId).IsRequired();
        builder.Property(t => t.TransactionNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(t => new { t.CompanyId, t.TransactionNumber }).IsUnique();
        builder.Property(t => t.TransactionDate).IsRequired();
        builder.Property(t => t.PostingDate);
        builder.Property(t => t.SourceDocumentType).HasMaxLength(50);
        builder.Property(t => t.SourceDocumentNumber).HasMaxLength(50);
        builder.Property(t => t.Reference).HasMaxLength(500);
        builder.Property(t => t.TotalCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.HasOne(t => t.Company).WithMany().HasForeignKey(t => t.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.TransactionType).WithMany().HasForeignKey(t => t.TransactionTypeId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class InventoryTransactionLineConfiguration : IEntityTypeConfiguration<InventoryTransactionLine>
{
    public void Configure(EntityTypeBuilder<InventoryTransactionLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.InventoryTransactionId).IsRequired();
        builder.HasIndex(l => l.InventoryTransactionId);
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.HasIndex(l => l.ItemId);
        builder.Property(l => l.WarehouseId).IsRequired();
        builder.Property(l => l.LotId);
        builder.Property(l => l.SerialId);
        builder.Property(l => l.Quantity).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(l => l.UomId).IsRequired();
        builder.Property(l => l.QuantityBase).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(l => l.UnitCost).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(l => l.LineCost).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(l => l.ResultingStatus).HasConversion<int>().HasDefaultValue(InventoryStatus.Available);
        builder.Property(l => l.LineNumber).IsRequired();
        builder.HasOne(l => l.InventoryTransaction).WithMany(t => t.Lines).HasForeignKey(l => l.InventoryTransactionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.Warehouse).WithMany().HasForeignKey(l => l.WarehouseId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.FromStorageLocation).WithMany().HasForeignKey(l => l.FromStorageLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.FromStorageBin).WithMany().HasForeignKey(l => l.FromStorageBinId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.ToStorageLocation).WithMany().HasForeignKey(l => l.ToStorageLocationId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.ToStorageBin).WithMany().HasForeignKey(l => l.ToStorageBinId).OnDelete(DeleteBehavior.Restrict);
    }
}
