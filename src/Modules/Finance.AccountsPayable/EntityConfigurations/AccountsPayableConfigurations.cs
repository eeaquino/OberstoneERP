using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Finance.AccountsPayable.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;

public class VendorConfiguration : IEntityTypeConfiguration<Vendor>
{
    public void Configure(EntityTypeBuilder<Vendor> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(v => v.CompanyId).IsRequired();
        builder.HasIndex(v => v.CompanyId);
        builder.Property(v => v.VendorGroupId);
        builder.Property(v => v.VendorNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(v => new { v.CompanyId, v.VendorNumber }).IsUnique();
        builder.Property(v => v.Name).IsRequired().HasMaxLength(200);
        builder.HasIndex(v => new { v.CompanyId, v.Name });
        builder.Property(v => v.LegalName).HasMaxLength(300);
        builder.Property(v => v.VendorType).HasConversion<int>().HasDefaultValue(VendorType.Supplier);
        builder.Property(v => v.TaxId).HasMaxLength(50);
        builder.Property(v => v.ContactName).HasMaxLength(200);
        builder.Property(v => v.Email).HasMaxLength(256);
        builder.Property(v => v.Phone).HasMaxLength(50);
        builder.Property(v => v.Phone2).HasMaxLength(50);
        builder.Property(v => v.Fax).HasMaxLength(50);
        builder.Property(v => v.Website).HasMaxLength(256);
        builder.Property(v => v.AddressLine1).HasMaxLength(200);
        builder.Property(v => v.AddressLine2).HasMaxLength(200);
        builder.Property(v => v.City).HasMaxLength(100);
        builder.Property(v => v.StateProvince).HasMaxLength(100);
        builder.Property(v => v.PostalCode).HasMaxLength(20);
        builder.Property(v => v.CountryCode).HasMaxLength(2);
        builder.Property(v => v.RemitAddressLine1).HasMaxLength(200);
        builder.Property(v => v.RemitAddressLine2).HasMaxLength(200);
        builder.Property(v => v.RemitCity).HasMaxLength(100);
        builder.Property(v => v.RemitStateProvince).HasMaxLength(100);
        builder.Property(v => v.RemitPostalCode).HasMaxLength(20);
        builder.Property(v => v.RemitCountryCode).HasMaxLength(2);
        builder.Property(v => v.DefaultCurrencyId);
        builder.Property(v => v.PaymentTermsId);
        builder.Property(v => v.PreferredPaymentMethod).HasConversion<int>().HasDefaultValue(PaymentMethod.Check);
        builder.Property(v => v.BankAccountNumber).HasMaxLength(50);
        builder.Property(v => v.BankRoutingNumber).HasMaxLength(50);
        builder.Property(v => v.BankName).HasMaxLength(200);
        builder.Property(v => v.IBAN).HasMaxLength(50);
        builder.Property(v => v.SwiftCode).HasMaxLength(20);
        builder.Property(v => v.AccountsPayableBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(v => v.DefaultTaxCodeId);
        builder.Property(v => v.Is1099Required).HasDefaultValue(false);
        builder.Property(v => v.Form1099Type).HasMaxLength(20);
        builder.Property(v => v.WithholdingTaxApplies).HasDefaultValue(false);
        builder.Property(v => v.WithholdingTaxRate).HasColumnType("decimal(5,2)").HasDefaultValue(0m);
        builder.Property(v => v.IsActive).HasDefaultValue(true);
        builder.Property(v => v.Notes).HasMaxLength(2000);
        builder.HasOne(v => v.Company).WithMany().HasForeignKey(v => v.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(v => v.VendorGroup).WithMany(g => g.Vendors).HasForeignKey(v => v.VendorGroupId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(v => v.DefaultCurrency).WithMany().HasForeignKey(v => v.DefaultCurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(v => v.PaymentTerms).WithMany().HasForeignKey(v => v.PaymentTermsId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VendorGroupConfiguration : IEntityTypeConfiguration<VendorGroup>
{
    public void Configure(EntityTypeBuilder<VendorGroup> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(g => g.CompanyId).IsRequired();
        builder.HasIndex(g => g.CompanyId);
        builder.Property(g => g.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(g => new { g.CompanyId, g.Code }).IsUnique();
        builder.Property(g => g.Name).IsRequired().HasMaxLength(200);
        builder.Property(g => g.Description).HasMaxLength(500);
        builder.Property(g => g.DefaultPaymentTermsId);
        builder.Property(g => g.DefaultPayableAccountId);
        builder.Property(g => g.DefaultExpenseAccountId);
        builder.Property(g => g.IsActive).HasDefaultValue(true);
        builder.HasOne(g => g.Company).WithMany().HasForeignKey(g => g.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(g => g.DefaultPaymentTerms).WithMany().HasForeignKey(g => g.DefaultPaymentTermsId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VendorInvoiceConfiguration : IEntityTypeConfiguration<VendorInvoice>
{
    public void Configure(EntityTypeBuilder<VendorInvoice> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(i => i.CompanyId).IsRequired();
        builder.HasIndex(i => i.CompanyId);
        builder.Property(i => i.SiteId);
        builder.Property(i => i.VendorId).IsRequired();
        builder.HasIndex(i => i.VendorId);
        builder.Property(i => i.InvoiceNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(i => new { i.CompanyId, i.InvoiceNumber }).IsUnique();
        builder.Property(i => i.VendorInvoiceNumber).IsRequired().HasMaxLength(100);
        builder.HasIndex(i => new { i.VendorId, i.VendorInvoiceNumber });
        builder.Property(i => i.InvoiceDate).IsRequired();
        builder.Property(i => i.ReceivedDate).IsRequired();
        builder.Property(i => i.DueDate).IsRequired();
        builder.HasIndex(i => new { i.CompanyId, i.DueDate });
        builder.Property(i => i.PaymentTermsId);
        builder.Property(i => i.PurchaseOrderNumber).HasMaxLength(100);
        builder.Property(i => i.Reference).HasMaxLength(500);
        builder.Property(i => i.CurrencyId).IsRequired();
        builder.Property(i => i.ExchangeRate).HasColumnType("decimal(19,8)").HasDefaultValue(1m);
        builder.Property(i => i.Subtotal).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.DiscountAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.WithholdingTaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.PaidAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Ignore(i => i.BalanceDue);
        builder.Property(i => i.FunctionalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.Status).HasConversion<int>().HasDefaultValue(VendorInvoiceStatus.Draft);
        builder.Property(i => i.InvoiceType).HasConversion<int>().HasDefaultValue(VendorInvoiceType.Standard);
        builder.Property(i => i.IsOnHold).HasDefaultValue(false);
        builder.Property(i => i.HoldReason).HasMaxLength(500);
        builder.Property(i => i.Notes).HasMaxLength(2000);
        builder.Property(i => i.InternalNotes).HasMaxLength(2000);
        builder.HasOne(i => i.Company).WithMany().HasForeignKey(i => i.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Site).WithMany().HasForeignKey(i => i.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Vendor).WithMany(v => v.Invoices).HasForeignKey(i => i.VendorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.PaymentTerms).WithMany().HasForeignKey(i => i.PaymentTermsId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Currency).WithMany().HasForeignKey(i => i.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VendorInvoiceLineConfiguration : IEntityTypeConfiguration<VendorInvoiceLine>
{
    public void Configure(EntityTypeBuilder<VendorInvoiceLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.VendorInvoiceId).IsRequired();
        builder.HasIndex(l => l.VendorInvoiceId);
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.ItemCode).HasMaxLength(50);
        builder.Property(l => l.Description).IsRequired().HasMaxLength(500);
        builder.Property(l => l.AccountId).IsRequired();
        builder.Property(l => l.Quantity).HasColumnType("decimal(19,4)").HasDefaultValue(1m);
        builder.Property(l => l.UnitOfMeasure).HasMaxLength(50);
        builder.Property(l => l.UnitPrice).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.DiscountPercent).HasColumnType("decimal(5,2)").HasDefaultValue(0m);
        builder.Property(l => l.DiscountAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.NetAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.StandardUnitCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.PurchasePriceVariance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.UpdateItemCost).HasDefaultValue(true);
        builder.Property(l => l.IsBillable).HasDefaultValue(false);
        builder.HasOne(l => l.VendorInvoice).WithMany(i => i.Lines).HasForeignKey(l => l.VendorInvoiceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Account).WithMany().HasForeignKey(l => l.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.VarianceAccount).WithMany().HasForeignKey(l => l.VarianceAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VendorPaymentConfiguration : IEntityTypeConfiguration<VendorPayment>
{
    public void Configure(EntityTypeBuilder<VendorPayment> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.HasIndex(p => p.CompanyId);
        builder.Property(p => p.SiteId);
        builder.Property(p => p.VendorId).IsRequired();
        builder.HasIndex(p => p.VendorId);
        builder.Property(p => p.PaymentNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(p => new { p.CompanyId, p.PaymentNumber }).IsUnique();
        builder.Property(p => p.PaymentDate).IsRequired();
        builder.Property(p => p.PaymentMethod).HasConversion<int>().IsRequired();
        builder.Property(p => p.Reference).HasMaxLength(100);
        builder.Property(p => p.CheckNumber).HasMaxLength(50);
        builder.Property(p => p.BankAccountId).IsRequired();
        builder.Property(p => p.CurrencyId).IsRequired();
        builder.Property(p => p.ExchangeRate).HasColumnType("decimal(19,8)").HasDefaultValue(1m);
        builder.Property(p => p.Amount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(p => p.FunctionalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(p => p.AllocatedAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Ignore(p => p.UnallocatedAmount);
        builder.Property(p => p.Status).HasConversion<int>().HasDefaultValue(VendorPaymentStatus.Draft);
        builder.Property(p => p.RemittanceNotes).HasMaxLength(500);
        builder.Property(p => p.Notes).HasMaxLength(2000);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Site).WithMany().HasForeignKey(p => p.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Vendor).WithMany(v => v.Payments).HasForeignKey(p => p.VendorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.BankAccount).WithMany().HasForeignKey(p => p.BankAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Currency).WithMany().HasForeignKey(p => p.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VendorPaymentAllocationConfiguration : IEntityTypeConfiguration<VendorPaymentAllocation>
{
    public void Configure(EntityTypeBuilder<VendorPaymentAllocation> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(a => a.VendorPaymentId).IsRequired();
        builder.HasIndex(a => a.VendorPaymentId);
        builder.Property(a => a.VendorInvoiceId).IsRequired();
        builder.HasIndex(a => a.VendorInvoiceId);
        builder.Property(a => a.Amount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(a => a.DiscountTaken).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(a => a.WithholdingTax).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(a => a.ExchangeGainLoss).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.HasOne(a => a.VendorPayment).WithMany(p => p.Allocations).HasForeignKey(a => a.VendorPaymentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(a => a.VendorInvoice).WithMany(i => i.PaymentAllocations).HasForeignKey(a => a.VendorInvoiceId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VendorDebitNoteConfiguration : IEntityTypeConfiguration<VendorDebitNote>
{
    public void Configure(EntityTypeBuilder<VendorDebitNote> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(d => d.CompanyId).IsRequired();
        builder.HasIndex(d => d.CompanyId);
        builder.Property(d => d.SiteId);
        builder.Property(d => d.VendorId).IsRequired();
        builder.HasIndex(d => d.VendorId);
        builder.Property(d => d.OriginalInvoiceId);
        builder.Property(d => d.DebitNoteNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(d => new { d.CompanyId, d.DebitNoteNumber }).IsUnique();
        builder.Property(d => d.DebitNoteDate).IsRequired();
        builder.Property(d => d.Reason).HasConversion<int>().IsRequired();
        builder.Property(d => d.Reference).HasMaxLength(500);
        builder.Property(d => d.CurrencyId).IsRequired();
        builder.Property(d => d.ExchangeRate).HasColumnType("decimal(19,8)").HasDefaultValue(1m);
        builder.Property(d => d.Subtotal).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(d => d.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(d => d.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(d => d.AppliedAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Ignore(d => d.RemainingDebit);
        builder.Property(d => d.FunctionalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(d => d.Status).HasConversion<int>().HasDefaultValue(VendorDebitNoteStatus.Draft);
        builder.Property(d => d.Notes).HasMaxLength(2000);
        builder.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.Site).WithMany().HasForeignKey(d => d.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.Vendor).WithMany(v => v.DebitNotes).HasForeignKey(d => d.VendorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.OriginalInvoice).WithMany().HasForeignKey(d => d.OriginalInvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.Currency).WithMany().HasForeignKey(d => d.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VendorDebitNoteLineConfiguration : IEntityTypeConfiguration<VendorDebitNoteLine>
{
    public void Configure(EntityTypeBuilder<VendorDebitNoteLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.VendorDebitNoteId).IsRequired();
        builder.HasIndex(l => l.VendorDebitNoteId);
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.ItemCode).HasMaxLength(50);
        builder.Property(l => l.Description).IsRequired().HasMaxLength(500);
        builder.Property(l => l.AccountId).IsRequired();
        builder.Property(l => l.Quantity).HasColumnType("decimal(19,4)").HasDefaultValue(1m);
        builder.Property(l => l.UnitOfMeasure).HasMaxLength(50);
        builder.Property(l => l.UnitPrice).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.NetAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.HasOne(l => l.VendorDebitNote).WithMany(d => d.Lines).HasForeignKey(l => l.VendorDebitNoteId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Account).WithMany().HasForeignKey(l => l.AccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VendorContractConfiguration : IEntityTypeConfiguration<VendorContract>
{
    public void Configure(EntityTypeBuilder<VendorContract> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.HasIndex(c => c.CompanyId);
        builder.Property(c => c.VendorId).IsRequired();
        builder.HasIndex(c => c.VendorId);
        builder.Property(c => c.ContractNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => new { c.CompanyId, c.ContractNumber }).IsUnique();
        builder.Property(c => c.Name).IsRequired().HasMaxLength(200);
        builder.Property(c => c.Description).HasMaxLength(500);
        builder.Property(c => c.ContractType).HasConversion<int>().IsRequired();
        builder.Property(c => c.StartDate).IsRequired();
        builder.Property(c => c.CommitmentAmount).HasColumnType("decimal(19,4)");
        builder.Property(c => c.MinimumOrderAmount).HasColumnType("decimal(19,4)");
        builder.Property(c => c.CurrencyId).IsRequired();
        builder.Property(c => c.AutoRenew).HasDefaultValue(false);
        builder.Property(c => c.Status).HasConversion<int>().HasDefaultValue(VendorContractStatus.Active);
        builder.Property(c => c.Notes).HasMaxLength(2000);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Vendor).WithMany().HasForeignKey(c => c.VendorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Currency).WithMany().HasForeignKey(c => c.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.PaymentTerms).WithMany().HasForeignKey(c => c.PaymentTermsId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VendorReturnConfiguration : IEntityTypeConfiguration<VendorReturn>
{
    public void Configure(EntityTypeBuilder<VendorReturn> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.SiteId);
        builder.Property(r => r.VendorId).IsRequired();
        builder.HasIndex(r => r.VendorId);
        builder.Property(r => r.OriginalInvoiceId);
        builder.Property(r => r.ReturnNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.ReturnNumber }).IsUnique();
        builder.Property(r => r.ReturnDate).IsRequired();
        builder.Property(r => r.Reason).HasConversion<int>().IsRequired();
        builder.Property(r => r.Reference).HasMaxLength(500);
        builder.Property(r => r.CurrencyId).IsRequired();
        builder.Property(r => r.ExchangeRate).HasColumnType("decimal(19,8)").HasDefaultValue(1m);
        builder.Property(r => r.Subtotal).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(VendorReturnStatus.Draft);
        builder.Property(r => r.TrackingNumber).HasMaxLength(100);
        builder.Property(r => r.Notes).HasMaxLength(2000);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.Site).WithMany().HasForeignKey(r => r.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.Vendor).WithMany().HasForeignKey(r => r.VendorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.OriginalInvoice).WithMany().HasForeignKey(r => r.OriginalInvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.Currency).WithMany().HasForeignKey(r => r.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VendorReturnLineConfiguration : IEntityTypeConfiguration<VendorReturnLine>
{
    public void Configure(EntityTypeBuilder<VendorReturnLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.VendorReturnId).IsRequired();
        builder.HasIndex(l => l.VendorReturnId);
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.ItemCode).HasMaxLength(50);
        builder.Property(l => l.Description).IsRequired().HasMaxLength(500);
        builder.Property(l => l.Quantity).HasColumnType("decimal(19,4)").HasDefaultValue(1m);
        builder.Property(l => l.UnitOfMeasure).HasMaxLength(50);
        builder.Property(l => l.UnitPrice).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.NetAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.AccountId).IsRequired();
        builder.Property(l => l.Notes).HasMaxLength(500);
        builder.HasOne(l => l.VendorReturn).WithMany(r => r.Lines).HasForeignKey(l => l.VendorReturnId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Account).WithMany().HasForeignKey(l => l.AccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VendorPaymentBatchConfiguration : IEntityTypeConfiguration<VendorPaymentBatch>
{
    public void Configure(EntityTypeBuilder<VendorPaymentBatch> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(b => b.CompanyId).IsRequired();
        builder.HasIndex(b => b.CompanyId);
        builder.Property(b => b.BatchNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(b => new { b.CompanyId, b.BatchNumber }).IsUnique();
        builder.Property(b => b.PaymentDate).IsRequired();
        builder.Property(b => b.DefaultPaymentMethod).HasConversion<int>().HasDefaultValue(PaymentMethod.Check);
        builder.Property(b => b.BankAccountId).IsRequired();
        builder.Property(b => b.CurrencyId).IsRequired();
        builder.Property(b => b.TotalPaymentAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(b => b.VendorCount).HasDefaultValue(0);
        builder.Property(b => b.PaymentCount).HasDefaultValue(0);
        builder.Property(b => b.Status).HasConversion<int>().HasDefaultValue(VendorPaymentBatchStatus.Draft);
        builder.Property(b => b.Notes).HasMaxLength(2000);
        builder.HasOne(b => b.Company).WithMany().HasForeignKey(b => b.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.BankAccount).WithMany().HasForeignKey(b => b.BankAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.Currency).WithMany().HasForeignKey(b => b.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VendorStatementReconciliationConfiguration : IEntityTypeConfiguration<VendorStatementReconciliation>
{
    public void Configure(EntityTypeBuilder<VendorStatementReconciliation> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.CompanyId).IsRequired();
        builder.HasIndex(s => s.CompanyId);
        builder.Property(s => s.VendorId).IsRequired();
        builder.HasIndex(s => s.VendorId);
        builder.Property(s => s.ReconciliationNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(s => new { s.CompanyId, s.ReconciliationNumber }).IsUnique();
        builder.Property(s => s.StatementDate).IsRequired();
        builder.Property(s => s.ReconciliationDate).IsRequired();
        builder.Property(s => s.VendorStatementBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.OurAPBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.Difference).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.InvoicesInTransit).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.PaymentsInTransit).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.Adjustments).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.ReconciledBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.CurrencyId).IsRequired();
        builder.Property(s => s.Status).HasConversion<int>().HasDefaultValue(VendorStatementReconciliationStatus.Draft);
        builder.Property(s => s.Notes).HasMaxLength(2000);
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Vendor).WithMany().HasForeignKey(s => s.VendorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Currency).WithMany().HasForeignKey(s => s.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ExpenseClaimConfiguration : IEntityTypeConfiguration<ExpenseClaim>
{
    public void Configure(EntityTypeBuilder<ExpenseClaim> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.HasIndex(c => c.CompanyId);
        builder.Property(c => c.SiteId);
        builder.Property(c => c.EmployeeVendorId).IsRequired();
        builder.HasIndex(c => c.EmployeeVendorId);
        builder.Property(c => c.ClaimNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => new { c.CompanyId, c.ClaimNumber }).IsUnique();
        builder.Property(c => c.ClaimDate).IsRequired();
        builder.Property(c => c.Purpose).HasMaxLength(500);
        builder.Property(c => c.CurrencyId).IsRequired();
        builder.Property(c => c.ExchangeRate).HasColumnType("decimal(19,8)").HasDefaultValue(1m);
        builder.Property(c => c.Subtotal).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.ReimbursableAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.NonReimbursableAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.AdvanceAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Ignore(c => c.NetReimbursement);
        builder.Property(c => c.Status).HasConversion<int>().HasDefaultValue(ExpenseClaimStatus.Draft);
        builder.Property(c => c.Notes).HasMaxLength(2000);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Site).WithMany().HasForeignKey(c => c.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.EmployeeVendor).WithMany().HasForeignKey(c => c.EmployeeVendorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Currency).WithMany().HasForeignKey(c => c.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.BankAccount).WithMany().HasForeignKey(c => c.BankAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.VendorPayment).WithMany().HasForeignKey(c => c.VendorPaymentId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ExpenseClaimLineConfiguration : IEntityTypeConfiguration<ExpenseClaimLine>
{
    public void Configure(EntityTypeBuilder<ExpenseClaimLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.ExpenseClaimId).IsRequired();
        builder.HasIndex(l => l.ExpenseClaimId);
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.ExpenseDate).IsRequired();
        builder.Property(l => l.ExpenseCategory).HasConversion<int>().IsRequired();
        builder.Property(l => l.Description).IsRequired().HasMaxLength(500);
        builder.Property(l => l.Amount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.AccountId).IsRequired();
        builder.Property(l => l.ReceiptNumber).HasMaxLength(50);
        builder.Property(l => l.ReceiptAttached).HasDefaultValue(false);
        builder.Property(l => l.IsReimbursable).HasDefaultValue(true);
        builder.Property(l => l.Notes).HasMaxLength(500);
        builder.HasOne(l => l.ExpenseClaim).WithMany(c => c.Lines).HasForeignKey(l => l.ExpenseClaimId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Account).WithMany().HasForeignKey(l => l.AccountId).OnDelete(DeleteBehavior.Restrict);
        // Preserve indexes previously created by the external relationship conventions.
        builder.HasIndex(l => l.CostCenterId);
        builder.HasIndex(l => l.ProfitCenterId);
        builder.HasIndex(l => l.InternalOrderId);
    }
}