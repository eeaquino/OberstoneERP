using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Finance.GeneralLedger.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

public class AccountBalanceConfiguration : IEntityTypeConfiguration<AccountBalance>
{
    public void Configure(EntityTypeBuilder<AccountBalance> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(b => b.CompanyId).IsRequired();
        builder.HasIndex(b => b.CompanyId);
        builder.HasIndex(b => new { b.AccountId, b.FiscalPeriodId }).IsUnique();
        builder.Property(b => b.OpeningDebit).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(b => b.OpeningCredit).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(b => b.PeriodDebit).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(b => b.PeriodCredit).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(b => b.ClosingDebit).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(b => b.ClosingCredit).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(b => b.NetBalance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.HasOne(b => b.Company).WithMany().HasForeignKey(b => b.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.FiscalPeriod).WithMany().HasForeignKey(b => b.FiscalPeriodId).OnDelete(DeleteBehavior.Restrict);
    }
}
