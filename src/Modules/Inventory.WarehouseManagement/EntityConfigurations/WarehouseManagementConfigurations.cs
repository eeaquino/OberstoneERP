using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Inventory.WarehouseManagement.Entities;

public class WarehouseConfiguration : IEntityTypeConfiguration<Warehouse>
{
    public void Configure(EntityTypeBuilder<Warehouse> builder)
    {
        builder.ConfigureBaseEntity();
        builder.ToTable("InventoryWarehouseManagementWarehouses");
        builder.Property(w => w.CompanyId).IsRequired();
        builder.HasIndex(w => w.CompanyId);
        builder.Property(w => w.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(w => new { w.CompanyId, w.Code }).IsUnique();
        builder.Property(w => w.Name).IsRequired().HasMaxLength(200);
        builder.Property(w => w.Address).HasMaxLength(500);
        builder.Property(w => w.WarehouseType).HasConversion<int>().HasDefaultValue(WarehouseType.Standard);
        builder.Property(w => w.IsReceivingAllowed).HasDefaultValue(true);
        builder.Property(w => w.IsShippingAllowed).HasDefaultValue(true);
        builder.Property(w => w.IsActive).HasDefaultValue(true);
        builder.HasOne(w => w.Company).WithMany().HasForeignKey(w => w.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(w => w.BinLocations).WithOne(b => b.Warehouse).HasForeignKey(b => b.WarehouseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(w => w.Zones).WithOne(z => z.Warehouse).HasForeignKey(z => z.WarehouseId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class WarehouseZoneConfiguration : IEntityTypeConfiguration<WarehouseZone>
{
    public void Configure(EntityTypeBuilder<WarehouseZone> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(z => z.CompanyId).IsRequired();
        builder.HasIndex(z => new { z.WarehouseId, z.Code }).IsUnique();
        builder.Property(z => z.Name).IsRequired().HasMaxLength(200);
        builder.Property(z => z.ZoneType).HasConversion<int>().HasDefaultValue(ZoneType.Storage);
        builder.Property(z => z.IsActive).HasDefaultValue(true);
        builder.HasOne(z => z.Company).WithMany().HasForeignKey(z => z.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(z => z.Warehouse).WithMany(w => w.Zones).HasForeignKey(z => z.WarehouseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(z => z.BinLocations).WithOne(b => b.Zone).HasForeignKey(b => b.ZoneId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class BinLocationConfiguration : IEntityTypeConfiguration<BinLocation>
{
    public void Configure(EntityTypeBuilder<BinLocation> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(b => b.CompanyId).IsRequired();
        builder.HasIndex(b => new { b.WarehouseId, b.Code }).IsUnique();
        builder.Property(b => b.Aisle).HasMaxLength(20);
        builder.Property(b => b.Rack).HasMaxLength(20);
        builder.Property(b => b.Shelf).HasMaxLength(20);
        builder.Property(b => b.MaxWeight).HasColumnType("decimal(12,3)").HasDefaultValue(0m);
        builder.Property(b => b.MaxVolume).HasColumnType("decimal(12,3)").HasDefaultValue(0m);
        builder.Property(b => b.IsPickable).HasDefaultValue(true);
        builder.Property(b => b.IsActive).HasDefaultValue(true);
        builder.HasOne(b => b.Company).WithMany().HasForeignKey(b => b.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.Warehouse).WithMany(w => w.BinLocations).HasForeignKey(b => b.WarehouseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(b => b.Zone).WithMany(z => z.BinLocations).HasForeignKey(b => b.ZoneId).OnDelete(DeleteBehavior.SetNull);
    }
}
