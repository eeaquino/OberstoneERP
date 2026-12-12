using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Finance.CashManagement.Entities;

public class BankAccountConfiguration : IEntityTypeConfiguration<BankAccount>
{
    public void Configure(EntityTypeBuilder<BankAccount> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(a => a.CompanyId).IsRequired();
        builder.HasIndex(a => a.CompanyId);
        builder.Property(a => a.AccountNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(a => new { a.CompanyId, a.AccountNumber }).IsUnique();
        builder.Property(a => a.Name).IsRequired().HasMaxLength(200);
        builder.Property(a => a.BankName).HasMaxLength(200);
        builder.Property(a => a.BranchCode).HasMaxLength(20);
        builder.Property(a => a.IBAN).HasMaxLength(34);
        builder.Property(a => a.SWIFT).HasMaxLength(11);
        builder.Property(a => a.CurrentBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(a => a.AvailableBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(a => a.LastReconciliationBalance).HasColumnType("decimal(19,4)");
        builder.Property(a => a.IsActive).HasDefaultValue(true);
        builder.HasOne(a => a.Company).WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Currency).WithMany().HasForeignKey(a => a.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(a => a.Transactions).WithOne(t => t.BankAccount).HasForeignKey(t => t.BankAccountId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(a => a.Reconciliations).WithOne(r => r.BankAccount).HasForeignKey(r => r.BankAccountId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class BankTransactionConfiguration : IEntityTypeConfiguration<BankTransaction>
{
    public void Configure(EntityTypeBuilder<BankTransaction> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.CompanyId).IsRequired();
        builder.HasIndex(t => t.CompanyId);
        builder.Property(t => t.TransactionDate).IsRequired();
        builder.Property(t => t.ValueDate).IsRequired();
        builder.Property(t => t.Reference).HasMaxLength(100);
        builder.Property(t => t.Description).HasMaxLength(500);
        builder.Property(t => t.Amount).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(t => t.TransactionType).HasConversion<int>();
        builder.HasOne(t => t.Company).WithMany().HasForeignKey(t => t.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.BankAccount).WithMany(a => a.Transactions).HasForeignKey(t => t.BankAccountId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(t => t.Reconciliation).WithMany(r => r.Transactions).HasForeignKey(t => t.ReconciliationId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class BankReconciliationConfiguration : IEntityTypeConfiguration<BankReconciliation>
{
    public void Configure(EntityTypeBuilder<BankReconciliation> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.StatementBalance).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(r => r.BookBalance).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(r => r.Difference).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(ReconciliationStatus.InProgress);
        builder.Property(r => r.Notes).HasMaxLength(1000);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.BankAccount).WithMany(a => a.Reconciliations).HasForeignKey(r => r.BankAccountId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class CashForecastConfiguration : IEntityTypeConfiguration<CashForecast>
{
    public void Configure(EntityTypeBuilder<CashForecast> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(f => f.CompanyId).IsRequired();
        builder.HasIndex(f => f.CompanyId);
        builder.Property(f => f.Name).IsRequired().HasMaxLength(200);
        builder.Property(f => f.ForecastDate).IsRequired();
        builder.Property(f => f.ProjectedInflow).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(f => f.ProjectedOutflow).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(f => f.NetCashFlow).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(f => f.OpeningBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(f => f.ClosingBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(f => f.PeriodType).HasConversion<int>().HasDefaultValue(ForecastPeriodType.Monthly);
        builder.Property(f => f.IsActive).HasDefaultValue(true);
        builder.HasOne(f => f.Company).WithMany().HasForeignKey(f => f.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(f => f.Currency).WithMany().HasForeignKey(f => f.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}
