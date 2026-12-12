using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Sales.Common.Entities;
using OberstoneERP.Modules.Sales.Quotes.Entities;

public class SalesQuoteConfiguration : IEntityTypeConfiguration<SalesQuote>
{
    public void Configure(EntityTypeBuilder<SalesQuote> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(q => q.CompanyId).IsRequired();
        builder.HasIndex(q => q.CompanyId);
        builder.Property(q => q.CustomerId).IsRequired();
        builder.HasIndex(q => q.CustomerId);
        builder.Property(q => q.QuoteNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(q => new { q.CompanyId, q.QuoteNumber }).IsUnique();
        builder.Property(q => q.Status).HasConversion<int>().HasDefaultValue(SalesQuoteStatus.Draft);
        builder.HasIndex(q => q.Status);
        builder.Property(q => q.CustomerReference).HasMaxLength(100);
        builder.Property(q => q.ShipToAddressLine1).HasMaxLength(200);
        builder.Property(q => q.ShipToAddressLine2).HasMaxLength(200);
        builder.Property(q => q.ShipToCity).HasMaxLength(100);
        builder.Property(q => q.ShipToStateProvince).HasMaxLength(100);
        builder.Property(q => q.ShipToPostalCode).HasMaxLength(20);
        builder.Property(q => q.ShipToCountryCode).HasMaxLength(2);
        builder.Property(q => q.BillToAddressLine1).HasMaxLength(200);
        builder.Property(q => q.BillToAddressLine2).HasMaxLength(200);
        builder.Property(q => q.BillToCity).HasMaxLength(100);
        builder.Property(q => q.BillToStateProvince).HasMaxLength(100);
        builder.Property(q => q.BillToPostalCode).HasMaxLength(20);
        builder.Property(q => q.BillToCountryCode).HasMaxLength(2);
        builder.Property(q => q.ExchangeRate).HasColumnType("decimal(19,8)").HasDefaultValue(1m);
        builder.Property(q => q.FreightTerms).HasMaxLength(50);
        builder.Property(q => q.Subtotal).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(q => q.DiscountPercent).HasColumnType("decimal(5,2)").HasDefaultValue(0m);
        builder.Property(q => q.DiscountAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(q => q.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(q => q.FreightAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(q => q.MiscellaneousAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(q => q.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(q => q.RejectionReason).HasMaxLength(500);
        builder.Property(q => q.Notes).HasMaxLength(2000);
        builder.Property(q => q.InternalNotes).HasMaxLength(2000);
        builder.HasOne(q => q.Company).WithMany().HasForeignKey(q => q.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(q => q.Customer).WithMany().HasForeignKey(q => q.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(q => q.Currency).WithMany().HasForeignKey(q => q.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(q => q.PaymentTerms).WithMany().HasForeignKey(q => q.PaymentTermsId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class SalesQuoteLineConfiguration : IEntityTypeConfiguration<SalesQuoteLine>
{
    public void Configure(EntityTypeBuilder<SalesQuoteLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.SalesQuoteId).IsRequired();
        builder.HasIndex(l => l.SalesQuoteId);
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.ItemCode).HasMaxLength(50);
        builder.Property(l => l.CustomerItemNumber).HasMaxLength(100);
        builder.Property(l => l.Description).IsRequired().HasMaxLength(500);
        builder.Property(l => l.Quantity).HasColumnType("decimal(19,4)");
        builder.Property(l => l.UnitOfMeasure).HasMaxLength(50);
        builder.Property(l => l.UnitPrice).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.DiscountPercent).HasColumnType("decimal(5,2)").HasDefaultValue(0m);
        builder.Property(l => l.DiscountAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.NetAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.Notes).HasMaxLength(500);
        builder.HasOne(l => l.SalesQuote).WithMany(q => q.Lines).HasForeignKey(l => l.SalesQuoteId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.Item).WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);
    }
}
