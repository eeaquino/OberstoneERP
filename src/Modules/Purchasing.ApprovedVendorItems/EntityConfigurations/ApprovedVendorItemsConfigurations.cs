using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Purchasing.ApprovedVendorItems.Entities;
using OberstoneERP.Modules.Purchasing.Common.Entities;

public class ApprovedVendorItemConfiguration : IEntityTypeConfiguration<ApprovedVendorItem>
{
    public void Configure(EntityTypeBuilder<ApprovedVendorItem> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(a => a.CompanyId).IsRequired();
        builder.HasIndex(a => a.CompanyId);
        builder.Property(a => a.VendorId).IsRequired();
        builder.HasIndex(a => new { a.VendorId, a.ItemId }).IsUnique();
        builder.Property(a => a.ItemId).IsRequired();
        builder.HasIndex(a => a.ItemId);
        builder.Property(a => a.Status).HasConversion<int>().HasDefaultValue(ApprovedVendorItemStatus.Active);
        builder.Property(a => a.VendorItemNumber).HasMaxLength(100);
        builder.Property(a => a.VendorItemDescription).HasMaxLength(500);
        builder.Property(a => a.MinimumOrderQuantity).HasColumnType("decimal(18,4)");
        builder.Property(a => a.OrderMultipleQuantity).HasColumnType("decimal(18,4)");
        builder.Property(a => a.MaximumOrderQuantity).HasColumnType("decimal(18,4)");
        builder.Property(a => a.AnnualVolumeQuantity).HasColumnType("decimal(18,4)");
        builder.Property(a => a.StandardUnitCost).HasColumnType("decimal(19,4)");
        builder.Property(a => a.LastPurchasePrice).HasColumnType("decimal(19,4)");
        builder.Property(a => a.OnTimeDeliveryPercent).HasColumnType("decimal(5,2)");
        builder.Property(a => a.QualityAcceptancePercent).HasColumnType("decimal(5,2)");
        builder.Property(a => a.TotalPurchasedQuantity).HasColumnType("decimal(18,4)");
        builder.Property(a => a.TotalPurchasedValue).HasColumnType("decimal(19,4)");
        builder.Property(a => a.PackagingUnitQuantity).HasColumnType("decimal(12,4)");
        builder.Property(a => a.PackagingUnitDescription).HasMaxLength(50);
        builder.Property(a => a.CountryOfOrigin).HasMaxLength(2);
        builder.Property(a => a.HsCode).HasMaxLength(20);
        builder.Property(a => a.Notes).HasMaxLength(500);
        builder.HasOne(a => a.Company).WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Vendor).WithMany().HasForeignKey(a => a.VendorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Item).WithMany().HasForeignKey(a => a.ItemId).OnDelete(DeleteBehavior.Restrict);
    }
}
