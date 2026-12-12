using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Finance.Treasury.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;

public class BankAccountConfiguration : IEntityTypeConfiguration<BankAccount>
{
    public void Configure(EntityTypeBuilder<BankAccount> builder)
    {
        builder.ConfigureBaseEntity();
        builder.ToTable("FinanceTreasuryBankAccounts");
        builder.Property(a => a.CompanyId).IsRequired();
        builder.HasIndex(a => a.CompanyId);
        builder.Property(a => a.SiteId);
        builder.Property(a => a.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(a => new { a.CompanyId, a.Code }).IsUnique();
        builder.Property(a => a.Name).IsRequired().HasMaxLength(200);
        builder.Property(a => a.BankName).IsRequired().HasMaxLength(200);
        builder.Property(a => a.BranchName).HasMaxLength(200);
        builder.Property(a => a.AccountNumber).IsRequired().HasMaxLength(50);
        builder.Property(a => a.IBAN).HasMaxLength(50);
        builder.Property(a => a.SwiftCode).HasMaxLength(20);
        builder.Property(a => a.RoutingNumber).HasMaxLength(50);
        builder.Property(a => a.AccountType).HasConversion<int>().IsRequired();
        builder.Property(a => a.CurrencyId).IsRequired();
        builder.Property(a => a.GLAccountId).IsRequired();
        builder.Property(a => a.BookBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(a => a.StatementBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(a => a.MinimumBalance).HasColumnType("decimal(19,4)");
        builder.Property(a => a.OverdraftLimit).HasColumnType("decimal(19,4)");
        builder.Property(a => a.InterestRate).HasColumnType("decimal(7,4)");
        builder.Property(a => a.AccountHolderName).HasMaxLength(200);
        builder.Property(a => a.BankAddressLine1).HasMaxLength(200);
        builder.Property(a => a.BankAddressLine2).HasMaxLength(200);
        builder.Property(a => a.BankCity).HasMaxLength(100);
        builder.Property(a => a.BankStateProvince).HasMaxLength(100);
        builder.Property(a => a.BankPostalCode).HasMaxLength(20);
        builder.Property(a => a.BankCountryCode).HasMaxLength(2);
        builder.Property(a => a.BankPhone).HasMaxLength(50);
        builder.Property(a => a.IsPrimary).HasDefaultValue(false);
        builder.Property(a => a.IsActive).HasDefaultValue(true);
        builder.Property(a => a.NextCheckNumber).HasDefaultValue(1);
        builder.Property(a => a.Notes).HasMaxLength(2000);
        builder.HasOne(a => a.Company).WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Site).WithMany().HasForeignKey(a => a.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Currency).WithMany().HasForeignKey(a => a.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.GLAccount).WithMany().HasForeignKey(a => a.GLAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class BankTransactionConfiguration : IEntityTypeConfiguration<BankTransaction>
{
    public void Configure(EntityTypeBuilder<BankTransaction> builder)
    {
        builder.ConfigureBaseEntity();
        builder.ToTable("FinanceTreasuryBankTransactions");
        builder.Property(t => t.CompanyId).IsRequired();
        builder.HasIndex(t => t.CompanyId);
        builder.Property(t => t.BankAccountId).IsRequired();
        builder.HasIndex(t => t.BankAccountId);
        builder.Property(t => t.TransactionNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(t => new { t.CompanyId, t.TransactionNumber }).IsUnique();
        builder.Property(t => t.TransactionDate).IsRequired();
        builder.Property(t => t.TransactionType).HasConversion<int>().IsRequired();
        builder.Property(t => t.Reference).HasMaxLength(100);
        builder.Property(t => t.Description).HasMaxLength(500);
        builder.Property(t => t.PayeePayer).HasMaxLength(200);
        builder.Property(t => t.DepositAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(t => t.WithdrawalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Ignore(t => t.NetAmount);
        builder.Property(t => t.RunningBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(t => t.Status).HasConversion<int>().HasDefaultValue(BankTransactionStatus.Unreconciled);
        builder.Property(t => t.SourceDocumentType).HasConversion<int>();
        builder.Property(t => t.Notes).HasMaxLength(2000);
        builder.HasOne(t => t.Company).WithMany().HasForeignKey(t => t.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.BankAccount).WithMany(a => a.Transactions).HasForeignKey(t => t.BankAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.BankReconciliation).WithMany(r => r.ReconciledTransactions).HasForeignKey(t => t.BankReconciliationId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class BankReconciliationConfiguration : IEntityTypeConfiguration<BankReconciliation>
{
    public void Configure(EntityTypeBuilder<BankReconciliation> builder)
    {
        builder.ConfigureBaseEntity();
        builder.ToTable("FinanceTreasuryBankReconciliations");
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.BankAccountId).IsRequired();
        builder.HasIndex(r => r.BankAccountId);
        builder.Property(r => r.StatementDate).IsRequired();
        builder.Property(r => r.StatementNumber).HasMaxLength(50);
        builder.Property(r => r.StatementBeginningBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.StatementEndingBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.BookBeginningBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.BookEndingBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.ClearedDeposits).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.ClearedWithdrawals).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.DepositsInTransit).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.OutstandingChecks).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.Difference).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(ReconciliationStatus.InProgress);
        builder.Property(r => r.Notes).HasMaxLength(2000);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.BankAccount).WithMany(a => a.Reconciliations).HasForeignKey(r => r.BankAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CashFlowCategoryConfiguration : IEntityTypeConfiguration<CashFlowCategory>
{
    public void Configure(EntityTypeBuilder<CashFlowCategory> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.HasIndex(c => c.CompanyId);
        builder.Property(c => c.ParentCategoryId);
        builder.Property(c => c.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => new { c.CompanyId, c.Code }).IsUnique();
        builder.Property(c => c.Name).IsRequired().HasMaxLength(200);
        builder.Property(c => c.Description).HasMaxLength(500);
        builder.Property(c => c.ActivityType).HasConversion<int>().IsRequired();
        builder.Property(c => c.Direction).HasConversion<int>().IsRequired();
        builder.Property(c => c.Level).HasDefaultValue(0);
        builder.Property(c => c.IsActive).HasDefaultValue(true);
        builder.Property(c => c.SortOrder).HasDefaultValue(0);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.ParentCategory).WithMany(c => c.ChildCategories).HasForeignKey(c => c.ParentCategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CashFlowForecastConfiguration : IEntityTypeConfiguration<CashFlowForecast>
{
    public void Configure(EntityTypeBuilder<CashFlowForecast> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(f => f.CompanyId).IsRequired();
        builder.HasIndex(f => f.CompanyId);
        builder.Property(f => f.BankAccountId);
        builder.Property(f => f.CashFlowCategoryId).IsRequired();
        builder.Property(f => f.CurrencyId).IsRequired();
        builder.Property(f => f.ForecastDate).IsRequired();
        builder.Property(f => f.ForecastType).HasConversion<int>().IsRequired();
        builder.Property(f => f.Description).HasMaxLength(500);
        builder.Property(f => f.Reference).HasMaxLength(200);
        builder.Property(f => f.InflowAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(f => f.OutflowAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Ignore(f => f.NetAmount);
        builder.Property(f => f.Probability).HasColumnType("decimal(5,2)").HasDefaultValue(100m);
        builder.Ignore(f => f.WeightedAmount);
        builder.Property(f => f.Source).HasConversion<int>().IsRequired();
        builder.Property(f => f.Status).HasConversion<int>().HasDefaultValue(CashFlowForecastStatus.Active);
        builder.Property(f => f.ActualAmount).HasColumnType("decimal(19,4)");
        builder.Property(f => f.Notes).HasMaxLength(2000);
        builder.HasOne(f => f.Company).WithMany().HasForeignKey(f => f.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(f => f.BankAccount).WithMany().HasForeignKey(f => f.BankAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(f => f.CashFlowCategory).WithMany(c => c.Forecasts).HasForeignKey(f => f.CashFlowCategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(f => f.Currency).WithMany().HasForeignKey(f => f.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class BankStatementConfiguration : IEntityTypeConfiguration<BankStatement>
{
    public void Configure(EntityTypeBuilder<BankStatement> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.CompanyId).IsRequired();
        builder.HasIndex(s => s.CompanyId);
        builder.Property(s => s.BankAccountId).IsRequired();
        builder.HasIndex(s => s.BankAccountId);
        builder.Property(s => s.StatementNumber).IsRequired().HasMaxLength(50);
        builder.Property(s => s.StatementDate).IsRequired();
        builder.Property(s => s.BeginningBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.EndingBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.TotalDeposits).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.TotalWithdrawals).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.ImportSource).HasConversion<int>().HasDefaultValue(BankStatementImportSource.Manual);
        builder.Property(s => s.OriginalFileName).HasMaxLength(255);
        builder.Property(s => s.Status).HasConversion<int>().HasDefaultValue(BankStatementStatus.Pending);
        builder.Property(s => s.Notes).HasMaxLength(2000);
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.BankAccount).WithMany().HasForeignKey(s => s.BankAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class BankStatementLineConfiguration : IEntityTypeConfiguration<BankStatementLine>
{
    public void Configure(EntityTypeBuilder<BankStatementLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.BankStatementId).IsRequired();
        builder.HasIndex(l => l.BankStatementId);
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.TransactionDate).IsRequired();
        builder.Property(l => l.LineType).HasConversion<int>().IsRequired();
        builder.Property(l => l.Reference).HasMaxLength(100);
        builder.Property(l => l.Description).HasMaxLength(500);
        builder.Property(l => l.PayeePayer).HasMaxLength(200);
        builder.Property(l => l.DepositAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.WithdrawalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.RunningBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.MatchStatus).HasConversion<int>().HasDefaultValue(BankStatementLineMatchStatus.Unmatched);
        builder.Property(l => l.MatchConfidence).HasColumnType("decimal(5,2)");
        builder.Property(l => l.SuggestedMatchNotes).HasMaxLength(500);
        builder.HasOne(l => l.BankStatement).WithMany(s => s.Lines).HasForeignKey(l => l.BankStatementId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.MatchedBankTransaction).WithMany().HasForeignKey(l => l.MatchedBankTransactionId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class BankDepositConfiguration : IEntityTypeConfiguration<BankDeposit>
{
    public void Configure(EntityTypeBuilder<BankDeposit> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(d => d.CompanyId).IsRequired();
        builder.HasIndex(d => d.CompanyId);
        builder.Property(d => d.BankAccountId).IsRequired();
        builder.HasIndex(d => d.BankAccountId);
        builder.Property(d => d.DepositNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(d => new { d.CompanyId, d.DepositNumber }).IsUnique();
        builder.Property(d => d.DepositDate).IsRequired();
        builder.Property(d => d.Reference).HasMaxLength(100);
        builder.Property(d => d.CurrencyId).IsRequired();
        builder.Property(d => d.CashAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(d => d.CheckAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(d => d.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(d => d.ItemCount).HasDefaultValue(0);
        builder.Property(d => d.Status).HasConversion<int>().HasDefaultValue(BankDepositStatus.Draft);
        builder.Property(d => d.Notes).HasMaxLength(2000);
        builder.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.BankAccount).WithMany().HasForeignKey(d => d.BankAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.Currency).WithMany().HasForeignKey(d => d.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.BankTransaction).WithMany().HasForeignKey(d => d.BankTransactionId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class BankDepositLineConfiguration : IEntityTypeConfiguration<BankDepositLine>
{
    public void Configure(EntityTypeBuilder<BankDepositLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.BankDepositId).IsRequired();
        builder.HasIndex(l => l.BankDepositId);
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.LineType).HasConversion<int>().IsRequired();
        builder.Property(l => l.Reference).HasMaxLength(100);
        builder.Property(l => l.PayerName).HasMaxLength(200);
        builder.Property(l => l.Amount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.Notes).HasMaxLength(500);
        builder.HasOne(l => l.BankDeposit).WithMany(d => d.Lines).HasForeignKey(l => l.BankDepositId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class BankFeeConfiguration : IEntityTypeConfiguration<BankFee>
{
    public void Configure(EntityTypeBuilder<BankFee> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(f => f.CompanyId).IsRequired();
        builder.HasIndex(f => f.CompanyId);
        builder.Property(f => f.BankAccountId).IsRequired();
        builder.HasIndex(f => f.BankAccountId);
        builder.Property(f => f.FeeNumber).IsRequired().HasMaxLength(50);
        builder.Property(f => f.FeeDate).IsRequired();
        builder.Property(f => f.FeeType).HasConversion<int>().IsRequired();
        builder.Property(f => f.Amount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(f => f.CurrencyId).IsRequired();
        builder.Property(f => f.ExchangeRate).HasColumnType("decimal(19,8)").HasDefaultValue(1m);
        builder.Property(f => f.FunctionalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(f => f.Description).HasMaxLength(500);
        builder.Property(f => f.Status).HasConversion<int>().HasDefaultValue(BankFeeStatus.Posted);
        builder.Property(f => f.Notes).HasMaxLength(1000);
        builder.HasOne(f => f.Company).WithMany().HasForeignKey(f => f.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(f => f.BankAccount).WithMany().HasForeignKey(f => f.BankAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(f => f.Currency).WithMany().HasForeignKey(f => f.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(f => f.ExpenseAccount).WithMany().HasForeignKey(f => f.ExpenseAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CashPoolingConfiguration : IEntityTypeConfiguration<CashPooling>
{
    public void Configure(EntityTypeBuilder<CashPooling> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.HasIndex(p => p.CompanyId);
        builder.Property(p => p.MasterBankAccountId).IsRequired();
        builder.Property(p => p.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(p => new { p.CompanyId, p.Code }).IsUnique();
        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Description).HasMaxLength(500);
        builder.Property(p => p.PoolingType).HasConversion<int>().HasDefaultValue(CashPoolingType.Notional);
        builder.Property(p => p.MinimumBalance).HasColumnType("decimal(19,4)");
        builder.Property(p => p.TargetBalance).HasColumnType("decimal(19,4)");
        builder.Property(p => p.IsActive).HasDefaultValue(true);
        builder.Property(p => p.Notes).HasMaxLength(2000);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.MasterBankAccount).WithMany().HasForeignKey(p => p.MasterBankAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CashPoolingAccountConfiguration : IEntityTypeConfiguration<CashPoolingAccount>
{
    public void Configure(EntityTypeBuilder<CashPoolingAccount> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(a => a.CashPoolingId).IsRequired();
        builder.HasIndex(a => a.CashPoolingId);
        builder.Property(a => a.BankAccountId).IsRequired();
        builder.Property(a => a.Priority).HasDefaultValue(0);
        builder.Property(a => a.MinimumBalance).HasColumnType("decimal(19,4)");
        builder.Property(a => a.MaximumBalance).HasColumnType("decimal(19,4)");
        builder.Property(a => a.Notes).HasMaxLength(500);
        builder.HasOne(a => a.CashPooling).WithMany(p => p.ParticipantAccounts).HasForeignKey(a => a.CashPoolingId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(a => a.BankAccount).WithMany().HasForeignKey(a => a.BankAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class InvestmentConfiguration : IEntityTypeConfiguration<Investment>
{
    public void Configure(EntityTypeBuilder<Investment> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(i => i.CompanyId).IsRequired();
        builder.HasIndex(i => i.CompanyId);
        builder.Property(i => i.InvestmentNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(i => new { i.CompanyId, i.InvestmentNumber }).IsUnique();
        builder.Property(i => i.Name).IsRequired().HasMaxLength(200);
        builder.Property(i => i.InvestmentType).HasConversion<int>().IsRequired();
        builder.Property(i => i.Counterparty).HasMaxLength(200);
        builder.Property(i => i.CurrencyId).IsRequired();
        builder.Property(i => i.PrincipalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.InterestRate).HasColumnType("decimal(7,4)").HasDefaultValue(0m);
        builder.Property(i => i.CurrentValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.AccruedInterest).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.StartDate).IsRequired();
        builder.Property(i => i.GLAccountId).IsRequired();
        builder.Property(i => i.Classification).HasConversion<int>().HasDefaultValue(InvestmentClassification.HeldToMaturity);
        builder.Property(i => i.Status).HasConversion<int>().HasDefaultValue(InvestmentStatus.Active);
        builder.Property(i => i.Notes).HasMaxLength(2000);
        builder.HasOne(i => i.Company).WithMany().HasForeignKey(i => i.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Currency).WithMany().HasForeignKey(i => i.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.GLAccount).WithMany().HasForeignKey(i => i.GLAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class InvestmentTransactionConfiguration : IEntityTypeConfiguration<InvestmentTransaction>
{
    public void Configure(EntityTypeBuilder<InvestmentTransaction> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.InvestmentId).IsRequired();
        builder.HasIndex(t => t.InvestmentId);
        builder.Property(t => t.TransactionDate).IsRequired();
        builder.Property(t => t.TransactionType).HasConversion<int>().IsRequired();
        builder.Property(t => t.Amount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(t => t.RunningPrincipal).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.HasOne(t => t.Investment).WithMany(i => i.Transactions).HasForeignKey(t => t.InvestmentId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class LoanConfiguration : IEntityTypeConfiguration<Loan>
{
    public void Configure(EntityTypeBuilder<Loan> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.HasIndex(l => l.CompanyId);
        builder.Property(l => l.LoanNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(l => new { l.CompanyId, l.LoanNumber }).IsUnique();
        builder.Property(l => l.Name).IsRequired().HasMaxLength(200);
        builder.Property(l => l.LenderName).HasMaxLength(200);
        builder.Property(l => l.CurrencyId).IsRequired();
        builder.Property(l => l.OriginalPrincipal).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.CurrentPrincipal).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.InterestRate).HasColumnType("decimal(7,4)").HasDefaultValue(0m);
        builder.Property(l => l.StartDate).IsRequired();
        builder.Property(l => l.MaturityDate);
        builder.Property(l => l.Status).HasConversion<int>().HasDefaultValue(LoanStatus.Active);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.Currency).WithMany().HasForeignKey(l => l.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class LoanScheduleLineConfiguration : IEntityTypeConfiguration<LoanScheduleLine>
{
    public void Configure(EntityTypeBuilder<LoanScheduleLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.LoanId).IsRequired();
        builder.HasIndex(s => s.LoanId);
        builder.Property(s => s.InstallmentNumber).IsRequired();
        builder.Property(s => s.DueDate).IsRequired();
        builder.Property(s => s.ScheduledPayment).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.PrincipalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.InterestAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.EndingPrincipal).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.HasOne(s => s.Loan).WithMany().HasForeignKey(s => s.LoanId).OnDelete(DeleteBehavior.Cascade);
        // Last payment pointer is distinct from each payment's optional schedule-line association.
        builder.HasOne(s => s.LoanTransaction).WithMany().HasForeignKey(s => s.LoanTransactionId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class LoanCovenantConfiguration : IEntityTypeConfiguration<LoanCovenant>
{
    public void Configure(EntityTypeBuilder<LoanCovenant> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.LoanId).IsRequired();
        builder.HasIndex(c => c.LoanId);
        builder.Property(c => c.Name).IsRequired().HasMaxLength(200);
        builder.Property(c => c.CovenantType).HasConversion<int>().IsRequired();
        builder.HasOne(c => c.Loan).WithMany().HasForeignKey(c => c.LoanId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class LoanTransactionConfiguration : IEntityTypeConfiguration<LoanTransaction>
{
    public void Configure(EntityTypeBuilder<LoanTransaction> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.LoanId).IsRequired();
        builder.HasIndex(t => t.LoanId);
        builder.Property(t => t.TransactionDate).IsRequired();
        builder.Property(t => t.TransactionType).HasConversion<int>().IsRequired();
        builder.Property(t => t.Amount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(t => t.PrincipalComponent).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.HasOne(t => t.Loan).WithMany().HasForeignKey(t => t.LoanId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(t => t.ScheduleLine).WithMany().HasForeignKey(t => t.ScheduleLineId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class PettyCashAccountConfiguration : IEntityTypeConfiguration<PettyCashAccount>
{
    public void Configure(EntityTypeBuilder<PettyCashAccount> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.HasIndex(p => p.CompanyId);
        builder.Property(p => p.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(p => new { p.CompanyId, p.Code }).IsUnique();
        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.CurrencyId).IsRequired();
        builder.Property(p => p.ImprestAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(p => p.CurrentBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(p => p.IsActive).HasDefaultValue(true);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Currency).WithMany().HasForeignKey(p => p.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class PettyCashTransactionConfiguration : IEntityTypeConfiguration<PettyCashTransaction>
{
    public void Configure(EntityTypeBuilder<PettyCashTransaction> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.PettyCashAccountId).IsRequired();
        builder.HasIndex(t => t.PettyCashAccountId);
        builder.Property(t => t.TransactionDate).IsRequired();
        builder.Property(t => t.TransactionType).HasConversion<int>().IsRequired();
        builder.Property(t => t.Amount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(t => t.Description).HasMaxLength(500);
        builder.HasOne(t => t.PettyCashAccount).WithMany().HasForeignKey(t => t.PettyCashAccountId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class TreasuryPositionConfiguration : IEntityTypeConfiguration<TreasuryPosition>
{
    public void Configure(EntityTypeBuilder<TreasuryPosition> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.HasIndex(p => p.CompanyId);
        builder.Property(p => p.PositionDate).IsRequired();
        builder.Property(p => p.OpeningBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(p => p.ClosingBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(p => p.TotalInflows).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(p => p.TotalOutflows).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}