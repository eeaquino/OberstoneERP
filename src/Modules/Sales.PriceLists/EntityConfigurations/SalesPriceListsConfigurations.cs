using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Sales.PriceLists.Entities;

public class CustomerPriceListConfiguration : IEntityTypeConfiguration<CustomerPriceList>
{
    public void Configure(EntityTypeBuilder<CustomerPriceList> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.HasIndex(p => p.CompanyId);
        builder.Property(p => p.CustomerId).IsRequired();
        builder.HasIndex(p => p.CustomerId);
        builder.Property(p => p.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(p => new { p.CompanyId, p.Code }).IsUnique();
        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Status).HasConversion<int>().HasDefaultValue(CustomerPriceListStatus.Draft);
        builder.Property(p => p.AgreementReference).HasMaxLength(100);
        builder.Property(p => p.TermsAndConditions).HasMaxLength(4000);
        builder.Property(p => p.Notes).HasMaxLength(2000);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Customer).WithMany().HasForeignKey(p => p.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Currency).WithMany().HasForeignKey(p => p.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CustomerPriceListItemConfiguration : IEntityTypeConfiguration<CustomerPriceListItem>
{
    public void Configure(EntityTypeBuilder<CustomerPriceListItem> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CustomerPriceListId).IsRequired();
        builder.HasIndex(l => l.CustomerPriceListId);
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.ItemId).IsRequired();
        builder.HasIndex(l => new { l.CustomerPriceListId, l.ItemId }).IsUnique();
        builder.Property(l => l.ItemCode).HasMaxLength(50);
        builder.Property(l => l.CustomerItemNumber).HasMaxLength(100);
        builder.Property(l => l.UnitPrice).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.UnitOfMeasure).HasMaxLength(50);
        builder.Property(l => l.MinimumOrderQuantity).HasColumnType("decimal(18,4)");
        builder.Property(l => l.OrderQuantityMultiple).HasColumnType("decimal(18,4)");
        builder.Property(l => l.MaximumOrderQuantity).HasColumnType("decimal(18,4)");
        builder.Property(l => l.Notes).HasMaxLength(500);
        builder.HasOne(l => l.CustomerPriceList).WithMany(p => p.Lines).HasForeignKey(l => l.CustomerPriceListId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.Item).WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CustomerVolumeDiscountConfiguration : IEntityTypeConfiguration<CustomerVolumeDiscount>
{
    public void Configure(EntityTypeBuilder<CustomerVolumeDiscount> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(v => v.CustomerPriceListItemId).IsRequired();
        builder.HasIndex(v => v.CustomerPriceListItemId);
        builder.Property(v => v.CompanyId).IsRequired();
        builder.Property(v => v.MinimumQuantity).HasColumnType("decimal(18,4)");
        builder.Property(v => v.MaximumQuantity).HasColumnType("decimal(18,4)");
        builder.Property(v => v.UnitPrice).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(v => v.DiscountPercent).HasColumnType("decimal(5,2)");
        builder.Property(v => v.DiscountAmount).HasColumnType("decimal(19,4)");
        builder.Property(v => v.TierLabel).HasMaxLength(100);
        builder.Property(v => v.Notes).HasMaxLength(500);
        builder.HasOne(v => v.CustomerPriceListItem).WithMany(l => l.VolumeDiscounts).HasForeignKey(v => v.CustomerPriceListItemId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(v => v.Company).WithMany().HasForeignKey(v => v.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
