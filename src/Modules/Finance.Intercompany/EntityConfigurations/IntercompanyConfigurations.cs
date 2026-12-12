using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Finance.Intercompany.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;

public class IntercompanyAgreementConfiguration : IEntityTypeConfiguration<IntercompanyAgreement>
{
    public void Configure(EntityTypeBuilder<IntercompanyAgreement> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(a => a.SourceCompanyId).IsRequired();
        builder.HasIndex(a => a.SourceCompanyId);
        builder.Property(a => a.TargetCompanyId).IsRequired();
        builder.HasIndex(a => a.TargetCompanyId);
        builder.Property(a => a.AgreementNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(a => new { a.TenantId, a.AgreementNumber }).IsUnique();
        builder.Property(a => a.Name).IsRequired().HasMaxLength(200);
        builder.Property(a => a.Description).HasMaxLength(500);
        builder.Property(a => a.AgreementType).HasConversion<int>().IsRequired();
        builder.Property(a => a.EffectiveFrom).IsRequired();
        builder.Property(a => a.CurrencyId).IsRequired();
        builder.Property(a => a.SourceReceivableAccountId).IsRequired();
        builder.Property(a => a.TargetPayableAccountId).IsRequired();
        builder.Property(a => a.MarkupPercent).HasColumnType("decimal(5,2)").HasDefaultValue(0m);
        builder.Property(a => a.Status).HasConversion<int>().HasDefaultValue(IntercompanyAgreementStatus.Active);
        builder.Property(a => a.AutoCreateElimination).HasDefaultValue(true);
        builder.Property(a => a.Notes).HasMaxLength(2000);
        builder.HasOne(a => a.SourceCompany).WithMany().HasForeignKey(a => a.SourceCompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.TargetCompany).WithMany().HasForeignKey(a => a.TargetCompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Currency).WithMany().HasForeignKey(a => a.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.SourceReceivableAccount).WithMany().HasForeignKey(a => a.SourceReceivableAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.TargetPayableAccount).WithMany().HasForeignKey(a => a.TargetPayableAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class IntercompanyTransactionConfiguration : IEntityTypeConfiguration<IntercompanyTransaction>
{
    public void Configure(EntityTypeBuilder<IntercompanyTransaction> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.IntercompanyAgreementId);
        builder.Property(t => t.SourceCompanyId).IsRequired();
        builder.HasIndex(t => t.SourceCompanyId);
        builder.Property(t => t.TargetCompanyId).IsRequired();
        builder.HasIndex(t => t.TargetCompanyId);
        builder.Property(t => t.TransactionNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(t => new { t.TenantId, t.TransactionNumber }).IsUnique();
        builder.Property(t => t.TransactionDate).IsRequired();
        builder.Property(t => t.TransactionType).HasConversion<int>().IsRequired();
        builder.Property(t => t.Description).HasMaxLength(500);
        builder.Property(t => t.Reference).HasMaxLength(200);
        builder.Property(t => t.CurrencyId).IsRequired();
        builder.Property(t => t.Amount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(t => t.ExchangeRate).HasColumnType("decimal(19,8)").HasDefaultValue(1m);
        builder.Property(t => t.SourceFunctionalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(t => t.TargetFunctionalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(t => t.Status).HasConversion<int>().HasDefaultValue(IntercompanyTransactionStatus.Draft);
        builder.Property(t => t.SourceFiscalPeriodId).IsRequired();
        builder.Property(t => t.TargetFiscalPeriodId).IsRequired();
        builder.Property(t => t.IsEliminated).HasDefaultValue(false);
        builder.Property(t => t.MatchingStatus).HasConversion<int>().HasDefaultValue(IntercompanyMatchingStatus.Unmatched);
        builder.Property(t => t.Notes).HasMaxLength(2000);
        builder.HasOne(t => t.IntercompanyAgreement).WithMany(a => a.Transactions).HasForeignKey(t => t.IntercompanyAgreementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.SourceCompany).WithMany().HasForeignKey(t => t.SourceCompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.TargetCompany).WithMany().HasForeignKey(t => t.TargetCompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.Currency).WithMany().HasForeignKey(t => t.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.SourceFiscalPeriod).WithMany().HasForeignKey(t => t.SourceFiscalPeriodId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.TargetFiscalPeriod).WithMany().HasForeignKey(t => t.TargetFiscalPeriodId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.MatchingTransaction).WithMany().HasForeignKey(t => t.MatchingTransactionId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class IntercompanyTransactionLineConfiguration : IEntityTypeConfiguration<IntercompanyTransactionLine>
{
    public void Configure(EntityTypeBuilder<IntercompanyTransactionLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.IntercompanyTransactionId).IsRequired();
        builder.HasIndex(l => l.IntercompanyTransactionId);
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.Description).IsRequired().HasMaxLength(500);
        builder.Property(l => l.ItemCode).HasMaxLength(50);
        builder.Property(l => l.SourceAccountId).IsRequired();
        builder.Property(l => l.TargetAccountId).IsRequired();
        // Preserve indexes previously created by the external relationship conventions.
        builder.HasIndex(l => l.SourceCostCenterId);
        builder.HasIndex(l => l.SourceProfitCenterId);
        builder.HasIndex(l => l.TargetCostCenterId);
        builder.HasIndex(l => l.TargetProfitCenterId);
        builder.Property(l => l.Quantity).HasColumnType("decimal(19,4)").HasDefaultValue(1m);
        builder.Property(l => l.UnitOfMeasure).HasMaxLength(50);
        builder.Property(l => l.UnitPrice).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.Amount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.HasOne(l => l.IntercompanyTransaction).WithMany(t => t.Lines).HasForeignKey(l => l.IntercompanyTransactionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.SourceAccount).WithMany().HasForeignKey(l => l.SourceAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.TargetAccount).WithMany().HasForeignKey(l => l.TargetAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ConsolidationGroupConfiguration : IEntityTypeConfiguration<ConsolidationGroup>
{
    public void Configure(EntityTypeBuilder<ConsolidationGroup> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(g => g.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(g => new { g.TenantId, g.Code }).IsUnique();
        builder.Property(g => g.Name).IsRequired().HasMaxLength(200);
        builder.Property(g => g.Description).HasMaxLength(500);
        builder.Property(g => g.ParentCompanyId).IsRequired();
        builder.Property(g => g.ConsolidationMethod).HasConversion<int>().HasDefaultValue(ConsolidationMethod.Full);
        builder.Property(g => g.IsActive).HasDefaultValue(true);
        builder.Property(g => g.Notes).HasMaxLength(2000);
        builder.HasOne(g => g.ParentCompany).WithMany().HasForeignKey(g => g.ParentCompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ConsolidationGroupCompanyConfiguration : IEntityTypeConfiguration<ConsolidationGroupCompany>
{
    public void Configure(EntityTypeBuilder<ConsolidationGroupCompany> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.ConsolidationGroupId).IsRequired();
        builder.HasIndex(c => c.ConsolidationGroupId);
        builder.Property(c => c.CompanyId).IsRequired();
        builder.HasIndex(c => new { c.ConsolidationGroupId, c.CompanyId }).IsUnique();
        builder.Property(c => c.OwnershipPercent).HasColumnType("decimal(5,2)").HasDefaultValue(100m);
        builder.Property(c => c.VotingRightsPercent).HasColumnType("decimal(5,2)").HasDefaultValue(100m);
        builder.Property(c => c.ConsolidationMethod).HasConversion<int>().HasDefaultValue(ConsolidationMethod.Full);
        builder.Property(c => c.Goodwill).HasColumnType("decimal(19,4)");
        builder.Property(c => c.MinorityInterest).HasColumnType("decimal(19,4)");
        builder.Property(c => c.IsActive).HasDefaultValue(true);
        builder.HasOne(c => c.ConsolidationGroup).WithMany(g => g.Companies).HasForeignKey(c => c.ConsolidationGroupId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ConsolidationEntryConfiguration : IEntityTypeConfiguration<ConsolidationEntry>
{
    public void Configure(EntityTypeBuilder<ConsolidationEntry> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(e => e.ConsolidationRunId).IsRequired();
        builder.HasIndex(e => e.ConsolidationRunId);
        builder.Property(e => e.EntryNumber).IsRequired().HasMaxLength(50);
        builder.Property(e => e.EntryDate).IsRequired();
        builder.Property(e => e.Description).HasMaxLength(500);
        builder.Property(e => e.DebitAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(e => e.CreditAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(e => e.SourceCompanyId).IsRequired();
        builder.Property(e => e.TargetCompanyId).IsRequired();
        builder.Property(e => e.FiscalPeriodId).IsRequired();
        builder.Property(e => e.EntryType).HasConversion<int>().IsRequired();
        builder.Property(e => e.Notes).HasMaxLength(2000);
        builder.HasOne(e => e.ConsolidationRun).WithMany(r => r.Entries).HasForeignKey(e => e.ConsolidationRunId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(e => e.ConsolidationRule).WithMany().HasForeignKey(e => e.ConsolidationRuleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.SourceCompany).WithMany().HasForeignKey(e => e.SourceCompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.TargetCompany).WithMany().HasForeignKey(e => e.TargetCompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ConsolidationRuleConfiguration : IEntityTypeConfiguration<ConsolidationRule>
{
    public void Configure(EntityTypeBuilder<ConsolidationRule> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.ConsolidationGroupId).IsRequired();
        builder.HasIndex(r => r.ConsolidationGroupId);
        builder.Property(r => r.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.ConsolidationGroupId, r.Code }).IsUnique();
        builder.Property(r => r.Name).IsRequired().HasMaxLength(200);
        builder.Property(r => r.RuleType).HasConversion<int>().IsRequired();
        builder.Property(r => r.Description).HasMaxLength(500);
        builder.Property(r => r.AccountFilter).HasMaxLength(500);
        builder.Property(r => r.Sequence).HasDefaultValue(0);
        builder.Property(r => r.IsActive).HasDefaultValue(true);
        builder.Property(r => r.Notes).HasMaxLength(2000);
        builder.HasOne(r => r.ConsolidationGroup).WithMany(g => g.Rules).HasForeignKey(r => r.ConsolidationGroupId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ConsolidationRunConfiguration : IEntityTypeConfiguration<ConsolidationRun>
{
    public void Configure(EntityTypeBuilder<ConsolidationRun> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.ConsolidationGroupId).IsRequired();
        builder.HasIndex(r => r.ConsolidationGroupId);
        builder.Property(r => r.FiscalPeriodId).IsRequired();
        builder.Property(r => r.RunNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.ConsolidationGroupId, r.RunNumber }).IsUnique();
        builder.Property(r => r.RunDate).IsRequired();
        builder.Property(r => r.CompaniesConsolidated).HasDefaultValue(0);
        builder.Property(r => r.EliminationEntriesCreated).HasDefaultValue(0);
        builder.Property(r => r.AdjustmentEntriesCreated).HasDefaultValue(0);
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(ConsolidationRunStatus.Draft);
        builder.Property(r => r.ErrorMessage).HasMaxLength(2000);
        builder.Property(r => r.Notes).HasMaxLength(2000);
        builder.HasOne(r => r.ConsolidationGroup).WithMany(g => g.Runs).HasForeignKey(r => r.ConsolidationGroupId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.FiscalPeriod).WithMany().HasForeignKey(r => r.FiscalPeriodId).OnDelete(DeleteBehavior.Restrict);
    }
}