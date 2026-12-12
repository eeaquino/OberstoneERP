using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Sales.Invoicing.Entities;

public class SalesInvoiceConfiguration : IEntityTypeConfiguration<SalesInvoice>
{
    public void Configure(EntityTypeBuilder<SalesInvoice> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(i => i.CompanyId).IsRequired();
        builder.Property(i => i.InvoiceNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(i => new { i.CompanyId, i.InvoiceNumber }).IsUnique();
        builder.Property(i => i.Status).HasConversion<int>().HasDefaultValue(InvoiceStatus.Draft);
        builder.Property(i => i.Subtotal).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.ShippingAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.DiscountAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.BalanceDue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.Notes).HasMaxLength(1000);
        builder.HasOne(i => i.Company).WithMany().HasForeignKey(i => i.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(i => i.Lines).WithOne(l => l.SalesInvoice).HasForeignKey(l => l.SalesInvoiceId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLine>
{
    public void Configure(EntityTypeBuilder<InvoiceLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.Description).HasMaxLength(500);
        builder.Property(l => l.Quantity).HasColumnType("decimal(15,4)").IsRequired();
        builder.Property(l => l.UnitPrice).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(l => l.DiscountPercent).HasColumnType("decimal(7,4)").HasDefaultValue(0m);
        builder.Property(l => l.LineTotal).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.SalesInvoice).WithMany(i => i.Lines).HasForeignKey(l => l.SalesInvoiceId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class CreditMemoConfiguration : IEntityTypeConfiguration<CreditMemo>
{
    public void Configure(EntityTypeBuilder<CreditMemo> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.Property(c => c.CreditMemoNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => new { c.CompanyId, c.CreditMemoNumber }).IsUnique();
        builder.Property(c => c.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.Reason).HasMaxLength(1000);
        builder.Property(c => c.Status).HasConversion<int>().HasDefaultValue(CreditMemoStatus.Draft);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
