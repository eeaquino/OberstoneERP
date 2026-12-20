using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Items.Entities;

/// <summary>
/// Entity type configurations for Inventory.Items module.
/// </summary>
public class ItemGroupConfiguration : IEntityTypeConfiguration<ItemGroup>
{
    public void Configure(EntityTypeBuilder<ItemGroup> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(g => g.CompanyId).IsRequired();
        builder.HasIndex(g => g.CompanyId);
        builder.Property(g => g.ParentItemGroupId);
        builder.Property(g => g.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(g => new { g.CompanyId, g.Code }).IsUnique();
        builder.Property(g => g.Name).IsRequired().HasMaxLength(200);
        builder.Property(g => g.Description).HasMaxLength(500);
        builder.Property(g => g.Level).HasDefaultValue(0);
        builder.Property(g => g.HierarchyPath).HasMaxLength(500);
        builder.Property(g => g.IsActive).HasDefaultValue(true);
        builder.Property(g => g.SortOrder).HasDefaultValue(0);
        builder.HasOne(g => g.ParentItemGroup).WithMany(g => g.ChildItemGroups).HasForeignKey(g => g.ParentItemGroupId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ItemConfiguration : IEntityTypeConfiguration<Item>
{
    public void Configure(EntityTypeBuilder<Item> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(i => i.CompanyId).IsRequired();
        builder.HasIndex(i => i.CompanyId);
        builder.Property(i => i.ItemGroupId).IsRequired();
        builder.HasIndex(i => i.ItemGroupId);
        builder.Property(i => i.ItemNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(i => new { i.CompanyId, i.ItemNumber }).IsUnique();
        builder.Property(i => i.Name).IsRequired().HasMaxLength(200);
        builder.Property(i => i.Description).HasMaxLength(1000);
        builder.Property(i => i.SearchKeywords).HasMaxLength(500);
        builder.Property(i => i.ItemType).HasConversion<int>().HasDefaultValue(ItemType.Purchased);
        builder.Property(i => i.ProductType).HasConversion<int>().HasDefaultValue(ItemProductType.Stock);
        builder.Property(i => i.BaseUomId).IsRequired();
        builder.Property(i => i.NetWeight).HasColumnType("decimal(12,4)");
        builder.Property(i => i.GrossWeight).HasColumnType("decimal(12,4)");
        builder.Property(i => i.Volume).HasColumnType("decimal(12,6)");
        builder.Property(i => i.CostingMethod).HasConversion<int>().HasDefaultValue(CostingMethod.AverageCosting);
        builder.Property(i => i.StandardCost).HasColumnType("decimal(19,4)");
        builder.Property(i => i.UnitCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.LastPurchasePrice).HasColumnType("decimal(19,4)");
        builder.Property(i => i.DefaultPrice).HasColumnType("decimal(19,4)");
        builder.Property(i => i.SerialTracking).HasConversion<int>().HasDefaultValue(SerialTrackingLevel.None);
        builder.Property(i => i.LotTracking).HasConversion<int>().HasDefaultValue(LotTrackingLevel.None);
        builder.Property(i => i.RevisionControl).HasConversion<int>().HasDefaultValue(RevisionControlMode.None);
        builder.Property(i => i.MinimumOrderQuantity).HasColumnType("decimal(18,4)");
        builder.Property(i => i.OrderMultipleQuantity).HasColumnType("decimal(18,4)");
        builder.Property(i => i.CommodityCode).HasMaxLength(20);
        builder.Property(i => i.CountryOfOrigin).HasMaxLength(2);
        builder.Property(i => i.DangerousGoodsCode).HasMaxLength(10);
        builder.Property(i => i.SetupStatus).HasConversion<int>().HasDefaultValue(PartSetupStatus.Draft);
        builder.Property(i => i.IsSetupManaged).HasDefaultValue(false);
        builder.Property(i => i.HasBeenActivated).HasDefaultValue(false);
        builder.HasIndex(i => new { i.TenantId, i.CompanyId, i.SetupStatus, i.ItemNumber });
        builder.Property(i => i.LifecycleStatus).HasConversion<int>().HasDefaultValue(ItemLifecycleStatus.Active);
        builder.Property(i => i.LifecycleChangeReason).HasMaxLength(500);
        builder.HasOne(i => i.ItemGroup).WithMany(g => g.Items).HasForeignKey(i => i.ItemGroupId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.CurrentRevision).WithMany().HasForeignKey(i => i.CurrentRevisionId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class ItemRevisionConfiguration : IEntityTypeConfiguration<ItemRevision>
{
    public void Configure(EntityTypeBuilder<ItemRevision> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.ItemId).IsRequired();
        builder.HasIndex(r => r.ItemId);
        builder.Property(r => r.CompanyId).IsRequired();
        builder.Property(r => r.RevisionCode).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.ItemId, r.RevisionCode }).IsUnique();
        builder.Property(r => r.ChangeDescription).HasMaxLength(1000);
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(RevisionStatus.Draft);
        builder.Property(r => r.Notes).HasMaxLength(2000);
        builder.Property(r => r.SortOrder).HasDefaultValue(0);
        builder.HasOne(r => r.Item).WithMany(i => i.Revisions).HasForeignKey(r => r.ItemId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ItemSiteConfiguration : IEntityTypeConfiguration<ItemSite>
{
    public void Configure(EntityTypeBuilder<ItemSite> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.ItemId).IsRequired();
        builder.HasIndex(s => s.ItemId);
        builder.Property(s => s.CompanyId).IsRequired();
        builder.Property(s => s.SiteId).IsRequired();
        builder.HasIndex(s => new { s.ItemId, s.SiteId }).IsUnique();
        builder.Property(s => s.AbcClass).HasConversion<int>().HasDefaultValue(ItemAbcClass.C);
        builder.Property(s => s.IsStocked).HasDefaultValue(true);
        builder.Property(s => s.IsPurchasable).HasDefaultValue(true);
        builder.Property(s => s.IsSellable).HasDefaultValue(true);
        builder.Property(s => s.SafetyStockQty).HasColumnType("decimal(18,4)");
        builder.Property(s => s.ReorderPointQty).HasColumnType("decimal(18,4)");
        builder.Property(s => s.MaxStockQty).HasColumnType("decimal(18,4)");
        builder.Property(s => s.MinStockQty).HasColumnType("decimal(18,4)");
        builder.Property(s => s.IsActive).HasDefaultValue(true);
        builder.HasOne(s => s.Item).WithMany(i => i.ItemSites).HasForeignKey(s => s.ItemId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ItemWarehouseConfiguration : IEntityTypeConfiguration<ItemWarehouse>
{
    public void Configure(EntityTypeBuilder<ItemWarehouse> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(w => w.ItemId).IsRequired();
        builder.HasIndex(w => w.ItemId);
        builder.Property(w => w.ItemSiteId).IsRequired();
        builder.Property(w => w.CompanyId).IsRequired();
        builder.Property(w => w.WarehouseId).IsRequired();
        builder.HasIndex(w => new { w.ItemId, w.WarehouseId }).IsUnique();
        builder.Property(w => w.SafetyStockQty).HasColumnType("decimal(18,4)");
        builder.Property(w => w.ReorderPointQty).HasColumnType("decimal(18,4)");
        builder.Property(w => w.MaxStockQty).HasColumnType("decimal(18,4)");
        builder.Property(w => w.MinStockQty).HasColumnType("decimal(18,4)");
        builder.Property(w => w.PutawayStrategy).HasConversion<int>();
        builder.Property(w => w.PickStrategy).HasConversion<int>();
        builder.Property(w => w.IsActive).HasDefaultValue(true);
        builder.HasOne(w => w.Item).WithMany().HasForeignKey(w => w.ItemId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(w => w.ItemSite).WithMany(s => s.ItemWarehouses).HasForeignKey(w => w.ItemSiteId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ItemBarcodeConfiguration : IEntityTypeConfiguration<ItemBarcode>
{
    public void Configure(EntityTypeBuilder<ItemBarcode> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(b => b.ItemId).IsRequired();
        builder.HasIndex(b => b.ItemId);
        builder.Property(b => b.CompanyId).IsRequired();
        builder.Property(b => b.Barcode).IsRequired().HasMaxLength(100);
        builder.HasIndex(b => new { b.CompanyId, b.Barcode }).IsUnique();
        builder.Property(b => b.BarcodeType).HasConversion<int>().HasDefaultValue(BarcodeType.Code128).HasSentinel(BarcodeType.Code128);
        builder.Property(b => b.Quantity).HasColumnType("decimal(18,4)");
        builder.Property(b => b.Description).HasMaxLength(200);
        builder.Property(b => b.IsActive).HasDefaultValue(true).HasSentinel(true);
        builder.HasOne(b => b.Item).WithMany(i => i.Barcodes).HasForeignKey(b => b.ItemId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ItemAlternativeConfiguration : IEntityTypeConfiguration<ItemAlternative>
{
    public void Configure(EntityTypeBuilder<ItemAlternative> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(a => a.ItemId).IsRequired();
        builder.HasIndex(a => a.ItemId);
        builder.Property(a => a.AlternativeItemId).IsRequired();
        builder.Property(a => a.CompanyId).IsRequired();
        builder.HasIndex(a => new { a.ItemId, a.AlternativeItemId }).IsUnique();
        builder.Property(a => a.Type).HasConversion<int>().HasDefaultValue(AlternativeType.Substitute);
        builder.Property(a => a.Priority).HasDefaultValue(1);
        builder.Property(a => a.ConversionFactor).HasColumnType("decimal(18,6)");
        builder.Property(a => a.Notes).HasMaxLength(500);
        builder.Property(a => a.IsActive).HasDefaultValue(true);
        builder.HasOne(a => a.Item).WithMany().HasForeignKey(a => a.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.AlternativeItem).WithMany().HasForeignKey(a => a.AlternativeItemId).OnDelete(DeleteBehavior.Restrict);
    }
}
