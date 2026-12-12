using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Finance.AccountsReceivable.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;

public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.HasIndex(c => c.CompanyId);
        builder.Property(c => c.CustomerGroupId);
        builder.Property(c => c.CustomerNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => new { c.CompanyId, c.CustomerNumber }).IsUnique();
        builder.Property(c => c.Name).IsRequired().HasMaxLength(200);
        builder.HasIndex(c => new { c.CompanyId, c.Name });
        builder.Property(c => c.LegalName).HasMaxLength(300);
        builder.Property(c => c.CustomerType).HasConversion<int>().HasDefaultValue(CustomerType.Business);
        builder.Property(c => c.TaxId).HasMaxLength(50);
        builder.Property(c => c.ContactName).HasMaxLength(200);
        builder.Property(c => c.Email).HasMaxLength(256);
        builder.Property(c => c.Phone).HasMaxLength(50);
        builder.Property(c => c.Phone2).HasMaxLength(50);
        builder.Property(c => c.Fax).HasMaxLength(50);
        builder.Property(c => c.Website).HasMaxLength(256);
        builder.Property(c => c.BillingAddressLine1).HasMaxLength(200);
        builder.Property(c => c.BillingAddressLine2).HasMaxLength(200);
        builder.Property(c => c.BillingCity).HasMaxLength(100);
        builder.Property(c => c.BillingStateProvince).HasMaxLength(100);
        builder.Property(c => c.BillingPostalCode).HasMaxLength(20);
        builder.Property(c => c.BillingCountryCode).HasMaxLength(2);
        builder.Property(c => c.ShippingAddressLine1).HasMaxLength(200);
        builder.Property(c => c.ShippingAddressLine2).HasMaxLength(200);
        builder.Property(c => c.ShippingCity).HasMaxLength(100);
        builder.Property(c => c.ShippingStateProvince).HasMaxLength(100);
        builder.Property(c => c.ShippingPostalCode).HasMaxLength(20);
        builder.Property(c => c.ShippingCountryCode).HasMaxLength(2);
        builder.Property(c => c.DefaultCurrencyId);
        builder.Property(c => c.PaymentTermsId);
        builder.Property(c => c.CreditLimit).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.CreditUsed).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Ignore(c => c.CreditAvailable);
        builder.Property(c => c.CreditCheckEnabled).HasDefaultValue(true);
        builder.Property(c => c.CreditStatus).HasConversion<int>().HasDefaultValue(CreditStatus.Good);
        builder.Property(c => c.AccountsReceivableBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.IsTaxExempt).HasDefaultValue(false);
        builder.Property(c => c.TaxExemptionNumber).HasMaxLength(50);
        builder.Property(c => c.IsActive).HasDefaultValue(true);
        builder.Property(c => c.Notes).HasMaxLength(2000);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.CustomerGroup).WithMany(g => g.Customers).HasForeignKey(c => c.CustomerGroupId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.DefaultCurrency).WithMany().HasForeignKey(c => c.DefaultCurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.PaymentTerms).WithMany().HasForeignKey(c => c.PaymentTermsId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CustomerGroupConfiguration : IEntityTypeConfiguration<CustomerGroup>
{
    public void Configure(EntityTypeBuilder<CustomerGroup> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(g => g.CompanyId).IsRequired();
        builder.HasIndex(g => g.CompanyId);
        builder.Property(g => g.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(g => new { g.CompanyId, g.Code }).IsUnique();
        builder.Property(g => g.Name).IsRequired().HasMaxLength(200);
        builder.Property(g => g.Description).HasMaxLength(500);
        builder.Property(g => g.DefaultPaymentTermsId);
        builder.Property(g => g.DefaultReceivableAccountId);
        builder.Property(g => g.DefaultRevenueAccountId);
        builder.Property(g => g.DefaultDiscountAccountId);
        builder.Property(g => g.CreditLimit).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(g => g.IsActive).HasDefaultValue(true);
        builder.HasOne(g => g.Company).WithMany().HasForeignKey(g => g.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(g => g.DefaultPaymentTerms).WithMany().HasForeignKey(g => g.DefaultPaymentTermsId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CustomerInvoiceConfiguration : IEntityTypeConfiguration<CustomerInvoice>
{
    public void Configure(EntityTypeBuilder<CustomerInvoice> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(i => i.CompanyId).IsRequired();
        builder.HasIndex(i => i.CompanyId);
        builder.Property(i => i.SiteId);
        builder.Property(i => i.CustomerId).IsRequired();
        builder.HasIndex(i => i.CustomerId);
        builder.Property(i => i.InvoiceNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(i => new { i.CompanyId, i.InvoiceNumber }).IsUnique();
        builder.Property(i => i.InvoiceDate).IsRequired();
        builder.Property(i => i.DueDate).IsRequired();
        builder.HasIndex(i => new { i.CompanyId, i.DueDate });
        builder.Property(i => i.PaymentTermsId);
        builder.Property(i => i.CustomerPurchaseOrder).HasMaxLength(100);
        builder.Property(i => i.Reference).HasMaxLength(500);
        builder.Property(i => i.CurrencyId).IsRequired();
        builder.Property(i => i.ExchangeRate).HasColumnType("decimal(19,8)").HasDefaultValue(1m);
        builder.Property(i => i.Subtotal).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.DiscountAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.PaidAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Ignore(i => i.BalanceDue);
        builder.Property(i => i.FunctionalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.Status).HasConversion<int>().HasDefaultValue(CustomerInvoiceStatus.Draft);
        builder.Property(i => i.BillingAddressLine1).HasMaxLength(200);
        builder.Property(i => i.BillingAddressLine2).HasMaxLength(200);
        builder.Property(i => i.BillingCity).HasMaxLength(100);
        builder.Property(i => i.BillingStateProvince).HasMaxLength(100);
        builder.Property(i => i.BillingPostalCode).HasMaxLength(20);
        builder.Property(i => i.BillingCountryCode).HasMaxLength(2);
        builder.Property(i => i.ShippingAddressLine1).HasMaxLength(200);
        builder.Property(i => i.ShippingAddressLine2).HasMaxLength(200);
        builder.Property(i => i.ShippingCity).HasMaxLength(100);
        builder.Property(i => i.ShippingStateProvince).HasMaxLength(100);
        builder.Property(i => i.ShippingPostalCode).HasMaxLength(20);
        builder.Property(i => i.ShippingCountryCode).HasMaxLength(2);
        builder.Property(i => i.Notes).HasMaxLength(2000);
        builder.Property(i => i.InternalNotes).HasMaxLength(2000);
        builder.HasOne(i => i.Company).WithMany().HasForeignKey(i => i.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Site).WithMany().HasForeignKey(i => i.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Customer).WithMany(c => c.Invoices).HasForeignKey(i => i.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Currency).WithMany().HasForeignKey(i => i.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.PaymentTerms).WithMany().HasForeignKey(i => i.PaymentTermsId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CustomerInvoiceLineConfiguration : IEntityTypeConfiguration<CustomerInvoiceLine>
{
    public void Configure(EntityTypeBuilder<CustomerInvoiceLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CustomerInvoiceId).IsRequired();
        builder.HasIndex(l => l.CustomerInvoiceId);
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.ItemCode).HasMaxLength(50);
        builder.Property(l => l.Description).IsRequired().HasMaxLength(500);
        builder.Property(l => l.RevenueAccountId).IsRequired();
        builder.Property(l => l.Quantity).HasColumnType("decimal(19,4)").HasDefaultValue(1m);
        builder.Property(l => l.UnitOfMeasure).HasMaxLength(50);
        builder.Property(l => l.UnitPrice).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.DiscountPercent).HasColumnType("decimal(5,2)").HasDefaultValue(0m);
        builder.Property(l => l.DiscountAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.NetAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.UnitCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.CostOfGoodsSold).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.StandardUnitCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.CostVariance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.HasOne(l => l.CustomerInvoice).WithMany(i => i.Lines).HasForeignKey(l => l.CustomerInvoiceId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.RevenueAccount).WithMany().HasForeignKey(l => l.RevenueAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.CostOfGoodsSoldAccount).WithMany().HasForeignKey(l => l.CostOfGoodsSoldAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CustomerCreditNoteConfiguration : IEntityTypeConfiguration<CustomerCreditNote>
{
    public void Configure(EntityTypeBuilder<CustomerCreditNote> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(n => n.CompanyId).IsRequired();
        builder.HasIndex(n => n.CompanyId);
        builder.Property(n => n.SiteId);
        builder.Property(n => n.CustomerId).IsRequired();
        builder.HasIndex(n => n.CustomerId);
        builder.Property(n => n.OriginalInvoiceId);
        builder.Property(n => n.CreditNoteNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(n => new { n.CompanyId, n.CreditNoteNumber }).IsUnique();
        builder.Property(n => n.CreditNoteDate).IsRequired();
        builder.Property(n => n.Reason).HasConversion<int>().IsRequired();
        builder.Property(n => n.Reference).HasMaxLength(500);
        builder.Property(n => n.CurrencyId).IsRequired();
        builder.Property(n => n.ExchangeRate).HasColumnType("decimal(19,8)").HasDefaultValue(1m);
        builder.Property(n => n.Subtotal).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(n => n.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(n => n.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(n => n.AppliedAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Ignore(n => n.RemainingCredit);
        builder.Property(n => n.FunctionalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(n => n.Status).HasConversion<int>().HasDefaultValue(CustomerCreditNoteStatus.Draft);
        builder.Property(n => n.Notes).HasMaxLength(2000);
        builder.HasOne(n => n.Company).WithMany().HasForeignKey(n => n.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(n => n.Site).WithMany().HasForeignKey(n => n.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(n => n.Customer).WithMany(c => c.CreditNotes).HasForeignKey(n => n.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(n => n.OriginalInvoice).WithMany().HasForeignKey(n => n.OriginalInvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(n => n.Currency).WithMany().HasForeignKey(n => n.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CustomerCreditNoteLineConfiguration : IEntityTypeConfiguration<CustomerCreditNoteLine>
{
    public void Configure(EntityTypeBuilder<CustomerCreditNoteLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CustomerCreditNoteId).IsRequired();
        builder.HasIndex(l => l.CustomerCreditNoteId);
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
        builder.HasOne(l => l.CustomerCreditNote).WithMany(n => n.Lines).HasForeignKey(l => l.CustomerCreditNoteId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Account).WithMany().HasForeignKey(l => l.AccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CustomerPaymentConfiguration : IEntityTypeConfiguration<CustomerPayment>
{
    public void Configure(EntityTypeBuilder<CustomerPayment> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.HasIndex(p => p.CompanyId);
        builder.Property(p => p.SiteId);
        builder.Property(p => p.CustomerId).IsRequired();
        builder.HasIndex(p => p.CustomerId);
        builder.Property(p => p.PaymentNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(p => new { p.CompanyId, p.PaymentNumber }).IsUnique();
        builder.Property(p => p.PaymentDate).IsRequired();
        builder.Property(p => p.PaymentMethod).HasConversion<int>().IsRequired();
        builder.Property(p => p.Reference).HasMaxLength(100);
        builder.Property(p => p.BankAccountId);
        builder.Property(p => p.CurrencyId).IsRequired();
        builder.Property(p => p.ExchangeRate).HasColumnType("decimal(19,8)").HasDefaultValue(1m);
        builder.Property(p => p.Amount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(p => p.FunctionalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(p => p.AllocatedAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Ignore(p => p.UnallocatedAmount);
        builder.Property(p => p.Status).HasConversion<int>().HasDefaultValue(CustomerPaymentStatus.Draft);
        builder.Property(p => p.Notes).HasMaxLength(2000);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Site).WithMany().HasForeignKey(p => p.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Customer).WithMany(c => c.Payments).HasForeignKey(p => p.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.BankAccount).WithMany().HasForeignKey(p => p.BankAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Currency).WithMany().HasForeignKey(p => p.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CustomerPaymentAllocationConfiguration : IEntityTypeConfiguration<CustomerPaymentAllocation>
{
    public void Configure(EntityTypeBuilder<CustomerPaymentAllocation> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(a => a.CustomerPaymentId).IsRequired();
        builder.HasIndex(a => a.CustomerPaymentId);
        builder.Property(a => a.CustomerInvoiceId).IsRequired();
        builder.HasIndex(a => a.CustomerInvoiceId);
        builder.Property(a => a.Amount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(a => a.DiscountTaken).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(a => a.WriteOffAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(a => a.ExchangeGainLoss).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.HasOne(a => a.CustomerPayment).WithMany(p => p.Allocations).HasForeignKey(a => a.CustomerPaymentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(a => a.CustomerInvoice).WithMany(i => i.PaymentAllocations).HasForeignKey(a => a.CustomerInvoiceId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CustomerRefundConfiguration : IEntityTypeConfiguration<CustomerRefund>
{
    public void Configure(EntityTypeBuilder<CustomerRefund> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.CustomerId).IsRequired();
        builder.HasIndex(r => r.CustomerId);
        builder.Property(r => r.RefundNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.RefundNumber }).IsUnique();
        builder.Property(r => r.RefundDate).IsRequired();
        builder.Property(r => r.RefundAmount).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(r => r.CurrencyId).IsRequired();
        builder.Property(r => r.RefundMethod).HasConversion<int>().IsRequired();
        builder.Property(r => r.Reference).HasMaxLength(100);
        builder.Property(r => r.CheckNumber).HasMaxLength(50);
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(CustomerRefundStatus.Draft);
        builder.Property(r => r.Reason).HasMaxLength(500);
        builder.Property(r => r.Notes).HasMaxLength(2000);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.Customer).WithMany().HasForeignKey(r => r.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.Currency).WithMany().HasForeignKey(r => r.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.BankAccount).WithMany().HasForeignKey(r => r.BankAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CustomerStatementConfiguration : IEntityTypeConfiguration<CustomerStatement>
{
    public void Configure(EntityTypeBuilder<CustomerStatement> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.CompanyId).IsRequired();
        builder.HasIndex(s => s.CompanyId);
        builder.Property(s => s.CustomerId).IsRequired();
        builder.HasIndex(s => s.CustomerId);
        builder.Property(s => s.StatementNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(s => new { s.CompanyId, s.StatementNumber }).IsUnique();
        builder.Property(s => s.StatementDate).IsRequired();
        builder.Property(s => s.PeriodStartDate).IsRequired();
        builder.Property(s => s.PeriodEndDate).IsRequired();
        builder.Property(s => s.OpeningBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.TotalInvoices).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.TotalCreditNotes).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.TotalPayments).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.ClosingBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.CurrencyId).IsRequired();
        builder.Property(s => s.Status).HasConversion<int>().HasDefaultValue(CustomerStatementStatus.Generated);
        builder.Property(s => s.SentToEmail).HasMaxLength(256);
        builder.Property(s => s.Notes).HasMaxLength(2000);
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Customer).WithMany().HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.StatementRun).WithMany(r => r.Statements).HasForeignKey(s => s.StatementRunId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Currency).WithMany().HasForeignKey(s => s.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class StatementRunConfiguration : IEntityTypeConfiguration<StatementRun>
{
    public void Configure(EntityTypeBuilder<StatementRun> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.RunNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.RunNumber }).IsUnique();
        builder.Property(r => r.RunDate).IsRequired();
        builder.Property(r => r.PeriodEndDate).IsRequired();
        builder.Property(r => r.TotalCustomers).HasDefaultValue(0);
        builder.Property(r => r.StatementsGenerated).HasDefaultValue(0);
        builder.Property(r => r.StatementsSent).HasDefaultValue(0);
        builder.Property(r => r.StatementsFailed).HasDefaultValue(0);
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(StatementRunStatus.Completed);
        builder.Property(r => r.Notes).HasMaxLength(2000);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class DunningLevelConfiguration : IEntityTypeConfiguration<DunningLevel>
{
    public void Configure(EntityTypeBuilder<DunningLevel> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(d => d.CompanyId).IsRequired();
        builder.HasIndex(d => d.CompanyId);
        builder.Property(d => d.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(d => new { d.CompanyId, d.Code }).IsUnique();
        builder.Property(d => d.Name).IsRequired().HasMaxLength(200);
        builder.Property(d => d.LevelNumber).IsRequired();
        builder.Property(d => d.DaysAfterDueDate).IsRequired();
        builder.Property(d => d.DunningFee).HasColumnType("decimal(19,4)");
        builder.Property(d => d.InterestRatePercent).HasColumnType("decimal(5,2)");
        builder.Property(d => d.MessageTemplate).HasMaxLength(4000);
        builder.Property(d => d.Action).HasConversion<int>().HasDefaultValue(DunningAction.SendReminder);
        builder.Property(d => d.IsActive).HasDefaultValue(true);
        builder.Property(d => d.SortOrder).HasDefaultValue(0);
        builder.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class DunningRunConfiguration : IEntityTypeConfiguration<DunningRun>
{
    public void Configure(EntityTypeBuilder<DunningRun> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.RunNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.RunNumber }).IsUnique();
        builder.Property(r => r.RunDate).IsRequired();
        builder.Property(r => r.CustomerFilter).HasMaxLength(500);
        builder.Property(r => r.TotalCustomersProcessed).HasDefaultValue(0);
        builder.Property(r => r.TotalDunningLettersGenerated).HasDefaultValue(0);
        builder.Property(r => r.TotalOverdueAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.TotalDunningFees).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(DunningRunStatus.Draft);
        builder.Property(r => r.Notes).HasMaxLength(2000);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class DunningRunLineConfiguration : IEntityTypeConfiguration<DunningRunLine>
{
    public void Configure(EntityTypeBuilder<DunningRunLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.DunningRunId).IsRequired();
        builder.HasIndex(l => l.DunningRunId);
        builder.Property(l => l.CustomerId).IsRequired();
        builder.HasIndex(l => l.CustomerId);
        builder.Property(l => l.DunningLevelId).IsRequired();
        builder.Property(l => l.DaysOverdue).HasDefaultValue(0);
        builder.Property(l => l.OverdueAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.DunningFee).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.InterestAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TotalAmountDue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.DunningLetterReference).HasMaxLength(100);
        builder.Property(l => l.Status).HasConversion<int>().HasDefaultValue(DunningRunLineStatus.Generated);
        builder.Property(l => l.Notes).HasMaxLength(2000);
        builder.HasOne(l => l.DunningRun).WithMany(r => r.Lines).HasForeignKey(l => l.DunningRunId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Customer).WithMany().HasForeignKey(l => l.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.CustomerInvoice).WithMany().HasForeignKey(l => l.CustomerInvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.DunningLevel).WithMany(d => d.DunningRunLines).HasForeignKey(l => l.DunningLevelId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AgingSnapshotConfiguration : IEntityTypeConfiguration<AgingSnapshot>
{
    public void Configure(EntityTypeBuilder<AgingSnapshot> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.CompanyId).IsRequired();
        builder.HasIndex(s => s.CompanyId);
        builder.Property(s => s.CustomerId).IsRequired();
        builder.HasIndex(s => s.CustomerId);
        builder.Property(s => s.SnapshotDate).IsRequired();
        builder.HasIndex(s => new { s.CustomerId, s.SnapshotDate }).IsUnique();
        builder.Property(s => s.CurrentBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.Amount1to30Days).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.Amount31to60Days).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.Amount61to90Days).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.AmountOver90Days).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.AmountOver180Days).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.AmountOver365Days).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.TotalOutstanding).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.AllowanceForDoubtfulAccounts).HasColumnType("decimal(19,4)");
        builder.Property(s => s.CurrencyId).IsRequired();
        builder.Property(s => s.Notes).HasMaxLength(2000);
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Customer).WithMany().HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Currency).WithMany().HasForeignKey(s => s.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class BadDebtWriteOffConfiguration : IEntityTypeConfiguration<BadDebtWriteOff>
{
    public void Configure(EntityTypeBuilder<BadDebtWriteOff> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(w => w.CompanyId).IsRequired();
        builder.HasIndex(w => w.CompanyId);
        builder.Property(w => w.CustomerId).IsRequired();
        builder.HasIndex(w => w.CustomerId);
        builder.Property(w => w.CustomerInvoiceId).IsRequired();
        builder.Property(w => w.WriteOffNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(w => new { w.CompanyId, w.WriteOffNumber }).IsUnique();
        builder.Property(w => w.WriteOffDate).IsRequired();
        builder.Property(w => w.WriteOffAmount).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(w => w.BadDebtExpenseAccountId).IsRequired();
        builder.Property(w => w.Method).HasConversion<int>().HasDefaultValue(BadDebtWriteOffMethod.DirectWriteOff);
        builder.Property(w => w.Status).HasConversion<int>().HasDefaultValue(BadDebtWriteOffStatus.Draft);
        builder.Property(w => w.Reason).HasMaxLength(500);
        builder.Property(w => w.Notes).HasMaxLength(2000);
        builder.HasOne(w => w.Company).WithMany().HasForeignKey(w => w.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(w => w.Customer).WithMany().HasForeignKey(w => w.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(w => w.CustomerInvoice).WithMany().HasForeignKey(w => w.CustomerInvoiceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(w => w.BadDebtExpenseAccount).WithMany().HasForeignKey(w => w.BadDebtExpenseAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(w => w.AllowanceAccount).WithMany().HasForeignKey(w => w.AllowanceAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}