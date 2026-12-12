using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Purchasing.Common.Entities;
using OberstoneERP.Modules.Purchasing.PurchaseQuotes.Entities;

public class RequestForQuoteConfiguration : IEntityTypeConfiguration<RequestForQuote>
{
    public void Configure(EntityTypeBuilder<RequestForQuote> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.RfqNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.RfqNumber }).IsUnique();
        builder.Property(r => r.Title).IsRequired().HasMaxLength(300);
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(PurchaseQuoteStatus.Draft);
        builder.Property(r => r.DeliveryAddressLine1).HasMaxLength(200);
        builder.Property(r => r.DeliveryAddressLine2).HasMaxLength(200);
        builder.Property(r => r.DeliveryCity).HasMaxLength(100);
        builder.Property(r => r.DeliveryStateProvince).HasMaxLength(100);
        builder.Property(r => r.DeliveryPostalCode).HasMaxLength(20);
        builder.Property(r => r.DeliveryCountryCode).HasMaxLength(2);
        builder.Property(r => r.TermsAndConditions).HasMaxLength(4000);
        builder.Property(r => r.Instructions).HasMaxLength(2000);
        builder.Property(r => r.Notes).HasMaxLength(2000);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class RfqLineConfiguration : IEntityTypeConfiguration<RfqLine>
{
    public void Configure(EntityTypeBuilder<RfqLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.RequestForQuoteId).IsRequired();
        builder.HasIndex(l => l.RequestForQuoteId);
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.ItemCode).HasMaxLength(50);
        builder.Property(l => l.Description).IsRequired().HasMaxLength(500);
        builder.Property(l => l.Quantity).HasColumnType("decimal(19,4)");
        builder.Property(l => l.UnitOfMeasure).HasMaxLength(50);
        builder.Property(l => l.EstimatedUnitPrice).HasColumnType("decimal(19,4)");
        builder.Property(l => l.SpecificationReference).HasMaxLength(200);
        builder.Property(l => l.Notes).HasMaxLength(500);
        builder.HasOne(l => l.RequestForQuote).WithMany(r => r.Lines).HasForeignKey(l => l.RequestForQuoteId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class RfqVendorConfiguration : IEntityTypeConfiguration<RfqVendor>
{
    public void Configure(EntityTypeBuilder<RfqVendor> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(v => v.RequestForQuoteId).IsRequired();
        builder.HasIndex(v => new { v.RequestForQuoteId, v.VendorId }).IsUnique();
        builder.Property(v => v.VendorId).IsRequired();
        builder.Property(v => v.CompanyId).IsRequired();
        builder.Property(v => v.DeclineReason).HasMaxLength(500);
        builder.HasOne(v => v.RequestForQuote).WithMany(r => r.Vendors).HasForeignKey(v => v.RequestForQuoteId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(v => v.Vendor).WithMany().HasForeignKey(v => v.VendorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(v => v.Company).WithMany().HasForeignKey(v => v.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VendorQuoteConfiguration : IEntityTypeConfiguration<VendorQuote>
{
    public void Configure(EntityTypeBuilder<VendorQuote> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(q => q.RequestForQuoteId).IsRequired();
        builder.HasIndex(q => q.RequestForQuoteId);
        builder.Property(q => q.VendorId).IsRequired();
        builder.Property(q => q.CompanyId).IsRequired();
        builder.Property(q => q.VendorQuoteNumber).HasMaxLength(100);
        builder.Property(q => q.Status).HasConversion<int>().HasDefaultValue(PurchaseQuoteStatus.Received);
        builder.Property(q => q.ExchangeRate).HasColumnType("decimal(19,8)").HasDefaultValue(1m);
        builder.Property(q => q.ShippingTerms).HasMaxLength(100);
        builder.Property(q => q.Subtotal).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(q => q.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(q => q.ShippingAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(q => q.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(q => q.Score).HasColumnType("decimal(5,2)");
        builder.Property(q => q.TermsAndConditions).HasMaxLength(4000);
        builder.Property(q => q.VendorNotes).HasMaxLength(2000);
        builder.Property(q => q.InternalNotes).HasMaxLength(2000);
        builder.HasOne(q => q.RequestForQuote).WithMany(r => r.VendorQuotes).HasForeignKey(q => q.RequestForQuoteId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(q => q.Vendor).WithMany().HasForeignKey(q => q.VendorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(q => q.Company).WithMany().HasForeignKey(q => q.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VendorQuoteLineConfiguration : IEntityTypeConfiguration<VendorQuoteLine>
{
    public void Configure(EntityTypeBuilder<VendorQuoteLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.VendorQuoteId).IsRequired();
        builder.HasIndex(l => l.VendorQuoteId);
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.ItemCode).HasMaxLength(50);
        builder.Property(l => l.Description).IsRequired().HasMaxLength(500);
        builder.Property(l => l.Quantity).HasColumnType("decimal(19,4)");
        builder.Property(l => l.UnitOfMeasure).HasMaxLength(50);
        builder.Property(l => l.UnitPrice).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.DiscountPercent).HasColumnType("decimal(5,2)").HasDefaultValue(0m);
        builder.Property(l => l.NetAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.Notes).HasMaxLength(500);
        builder.HasOne(l => l.VendorQuote).WithMany(q => q.Lines).HasForeignKey(l => l.VendorQuoteId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
