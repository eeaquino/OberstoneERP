using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Purchasing.Common.Entities;
using OberstoneERP.Modules.Purchasing.PriceLists.Entities;

public class PriceListConfiguration : IEntityTypeConfiguration<PriceList>
{
    public void Configure(EntityTypeBuilder<PriceList> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.HasIndex(p => p.CompanyId);
        builder.Property(p => p.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(p => new { p.CompanyId, p.Code }).IsUnique();
        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Type).HasConversion<int>().HasDefaultValue(PriceListType.Purchase);
        builder.Property(p => p.Status).HasConversion<int>().HasDefaultValue(PriceListStatus.Draft);
        builder.Property(p => p.TermsAndConditions).HasMaxLength(4000);
        builder.Property(p => p.Notes).HasMaxLength(2000);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Vendor).WithMany().HasForeignKey(p => p.VendorId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class PriceListLineConfiguration : IEntityTypeConfiguration<PriceListLine>
{
    public void Configure(EntityTypeBuilder<PriceListLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.PriceListId).IsRequired();
        builder.HasIndex(l => l.PriceListId);
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.HasIndex(l => new { l.PriceListId, l.ItemId, l.MinimumQuantity }).IsUnique();
        builder.Property(l => l.ItemCode).HasMaxLength(50);
        builder.Property(l => l.VendorItemNumber).HasMaxLength(100);
        builder.Property(l => l.UnitPrice).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.UnitOfMeasure).HasMaxLength(50);
        builder.Property(l => l.MinimumQuantity).HasColumnType("decimal(18,4)");
        builder.Property(l => l.MaximumQuantity).HasColumnType("decimal(18,4)");
        builder.Property(l => l.Notes).HasMaxLength(500);
        builder.HasOne(l => l.PriceList).WithMany(p => p.Lines).HasForeignKey(l => l.PriceListId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.Item).WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VolumeDiscountConfiguration : IEntityTypeConfiguration<VolumeDiscount>
{
    public void Configure(EntityTypeBuilder<VolumeDiscount> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(v => v.PriceListLineId).IsRequired();
        builder.HasIndex(v => v.PriceListLineId);
        builder.Property(v => v.CompanyId).IsRequired();
        builder.Property(v => v.MinimumQuantity).HasColumnType("decimal(18,4)");
        builder.Property(v => v.MaximumQuantity).HasColumnType("decimal(18,4)");
        builder.Property(v => v.UnitPrice).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(v => v.DiscountPercent).HasColumnType("decimal(5,2)");
        builder.Property(v => v.DiscountAmount).HasColumnType("decimal(19,4)");
        builder.Property(v => v.TierLabel).HasMaxLength(100);
        builder.Property(v => v.Notes).HasMaxLength(500);
        builder.HasOne(v => v.PriceListLine).WithMany(l => l.VolumeDiscounts).HasForeignKey(v => v.PriceListLineId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(v => v.Company).WithMany().HasForeignKey(v => v.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
