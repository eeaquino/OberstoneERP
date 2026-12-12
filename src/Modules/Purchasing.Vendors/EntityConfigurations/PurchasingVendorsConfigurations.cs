using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Purchasing.Vendors.Entities;

public class VendorPurchasingConfiguration : IEntityTypeConfiguration<VendorPurchasing>
{
    public void Configure(EntityTypeBuilder<VendorPurchasing> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(v => v.VendorId).IsRequired();
        builder.HasIndex(v => new { v.VendorId }).IsUnique();
        builder.Property(v => v.CompanyId).IsRequired();
        builder.HasIndex(v => v.CompanyId);
        builder.Property(v => v.PurchasingContactName).HasMaxLength(200);
        builder.Property(v => v.PurchasingContactEmail).HasMaxLength(256);
        builder.Property(v => v.PurchasingContactPhone).HasMaxLength(50);
        builder.Property(v => v.QualityContactName).HasMaxLength(200);
        builder.Property(v => v.QualityContactEmail).HasMaxLength(256);
        builder.Property(v => v.LogisticsContactName).HasMaxLength(200);
        builder.Property(v => v.LogisticsContactEmail).HasMaxLength(256);
        builder.Property(v => v.AverageLeadTimeDays).HasColumnType("decimal(8,2)");
        builder.Property(v => v.OnTimeDeliveryPercent).HasColumnType("decimal(5,2)");
        builder.Property(v => v.QualityAcceptancePercent).HasColumnType("decimal(5,2)");
        builder.Property(v => v.AverageQuoteResponseDays).HasColumnType("decimal(5,2)");
        builder.Property(v => v.TotalPurchaseValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(v => v.MinimumOrderValue).HasColumnType("decimal(19,4)");
        builder.Property(v => v.VendorCustomerNumber).HasMaxLength(100);
        builder.Property(v => v.Certifications).HasMaxLength(500);
        builder.Property(v => v.DiversityClassification).HasMaxLength(100);
        builder.Property(v => v.Notes).HasMaxLength(2000);
        builder.HasOne(v => v.Vendor).WithOne().HasForeignKey<VendorPurchasing>(v => v.VendorId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(v => v.Company).WithMany().HasForeignKey(v => v.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VendorContactConfiguration : IEntityTypeConfiguration<VendorContact>
{
    public void Configure(EntityTypeBuilder<VendorContact> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.VendorId).IsRequired();
        builder.HasIndex(c => c.VendorId);
        builder.Property(c => c.CompanyId).IsRequired();
        builder.Property(c => c.Name).IsRequired().HasMaxLength(200);
        builder.Property(c => c.Title).HasMaxLength(150);
        builder.Property(c => c.Department).HasMaxLength(150);
        builder.Property(c => c.Email).HasMaxLength(256);
        builder.Property(c => c.Phone).HasMaxLength(50);
        builder.Property(c => c.Mobile).HasMaxLength(50);
        builder.Property(c => c.Notes).HasMaxLength(500);
        builder.HasOne(c => c.Vendor).WithMany().HasForeignKey(c => c.VendorId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.ContactType).WithMany().HasForeignKey(c => c.ContactTypeId).OnDelete(DeleteBehavior.SetNull);
    }
}
