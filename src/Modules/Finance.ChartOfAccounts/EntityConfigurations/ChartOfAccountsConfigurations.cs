using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;

public class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public void Configure(EntityTypeBuilder<Account> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(a => a.CompanyId).IsRequired();
        builder.HasIndex(a => a.CompanyId);
        builder.Property(a => a.AccountTypeId).IsRequired();
        builder.Property(a => a.AccountGroupId);
        builder.Property(a => a.AccountNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(a => new { a.CompanyId, a.AccountNumber }).IsUnique();
        builder.Property(a => a.Name).IsRequired().HasMaxLength(200);
        builder.Property(a => a.Description).HasMaxLength(500);
        builder.Property(a => a.IsPostingAllowed).HasDefaultValue(true);
        builder.Property(a => a.IsControlAccount).HasDefaultValue(false);
        builder.Property(a => a.ControlAccountType).HasConversion<int>();
        builder.Property(a => a.RequiresCostCenter).HasDefaultValue(false);
        builder.Property(a => a.RequiresProfitCenter).HasDefaultValue(false);
        builder.Property(a => a.IsBankAccount).HasDefaultValue(false);
        builder.Property(a => a.IsCashAccount).HasDefaultValue(false);
        builder.Property(a => a.Balance).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(a => a.IsActive).HasDefaultValue(true);
        builder.HasOne(a => a.Company).WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.AccountType).WithMany(t => t.Accounts).HasForeignKey(a => a.AccountTypeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.AccountGroup).WithMany(g => g.Accounts).HasForeignKey(a => a.AccountGroupId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Currency).WithMany().HasForeignKey(a => a.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AccountGroupConfiguration : IEntityTypeConfiguration<AccountGroup>
{
    public void Configure(EntityTypeBuilder<AccountGroup> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(g => g.CompanyId).IsRequired();
        builder.HasIndex(g => g.CompanyId);
        builder.Property(g => g.ParentAccountGroupId);
        builder.Property(g => g.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(g => new { g.CompanyId, g.Code }).IsUnique();
        builder.Property(g => g.Name).IsRequired().HasMaxLength(200);
        builder.Property(g => g.Description).HasMaxLength(500);
        builder.Property(g => g.Level).HasDefaultValue(0);
        builder.Property(g => g.HierarchyPath).HasMaxLength(500);
        builder.Property(g => g.IsActive).HasDefaultValue(true);
        builder.Property(g => g.SortOrder).HasDefaultValue(0);
        builder.HasOne(g => g.Company).WithMany().HasForeignKey(g => g.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(g => g.ParentAccountGroup).WithMany(g => g.ChildAccountGroups).HasForeignKey(g => g.ParentAccountGroupId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AccountTypeConfiguration : IEntityTypeConfiguration<AccountType>
{
    public void Configure(EntityTypeBuilder<AccountType> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(t => new { t.TenantId, t.Code }).IsUnique();
        builder.Property(t => t.Name).IsRequired().HasMaxLength(200);
        builder.Property(t => t.Description).HasMaxLength(500);
        builder.Property(t => t.Category).HasConversion<int>().IsRequired();
        builder.Property(t => t.NormalBalance).HasConversion<int>().IsRequired();
        builder.Property(t => t.IsActive).HasDefaultValue(true);
        builder.Property(t => t.SortOrder).HasDefaultValue(0);
    }
}

public class FiscalYearConfiguration : IEntityTypeConfiguration<FiscalYear>
{
    public void Configure(EntityTypeBuilder<FiscalYear> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(y => y.CompanyId).IsRequired();
        builder.HasIndex(y => y.CompanyId);
        builder.Property(y => y.Name).IsRequired().HasMaxLength(50);
        builder.HasIndex(y => new { y.CompanyId, y.Name }).IsUnique();
        builder.Property(y => y.StartDate).IsRequired();
        builder.Property(y => y.EndDate).IsRequired();
        builder.Property(y => y.Status).HasConversion<int>().HasDefaultValue(FiscalYearStatus.Open);
        builder.Property(y => y.IsCurrent).HasDefaultValue(false);
        builder.Property(y => y.Code).IsRequired().HasMaxLength(20);
        builder.HasIndex(y => new { y.CompanyId, y.Code }).IsUnique();
        builder.Property(y => y.NumberOfPeriods).HasDefaultValue(12);
        builder.HasOne(y => y.Company).WithMany().HasForeignKey(y => y.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class FiscalPeriodConfiguration : IEntityTypeConfiguration<FiscalPeriod>
{
    public void Configure(EntityTypeBuilder<FiscalPeriod> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.FiscalYearId).IsRequired();
        builder.HasIndex(p => p.FiscalYearId);
        builder.Property(p => p.PeriodNumber).IsRequired();
        builder.HasIndex(p => new { p.FiscalYearId, p.PeriodNumber }).IsUnique();
        builder.Property(p => p.Name).IsRequired().HasMaxLength(50);
        builder.Property(p => p.StartDate).IsRequired();
        builder.Property(p => p.EndDate).IsRequired();
        builder.Property(p => p.Status).HasConversion<int>().HasDefaultValue(FiscalPeriodStatus.Open);
        builder.Property(p => p.IsAdjustmentPeriod).HasDefaultValue(false);
        builder.Property(p => p.CompanyId).IsRequired();
        builder.HasIndex(p => p.CompanyId);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.FiscalYear).WithMany(y => y.FiscalPeriods).HasForeignKey(p => p.FiscalYearId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class JournalEntryConfiguration : IEntityTypeConfiguration<JournalEntry>
{
    public void Configure(EntityTypeBuilder<JournalEntry> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(j => j.CompanyId).IsRequired();
        builder.HasIndex(j => j.CompanyId);
        builder.Property(j => j.SiteId);
        builder.Property(j => j.FiscalPeriodId).IsRequired();
        builder.HasIndex(j => j.FiscalPeriodId);
        builder.Property(j => j.EntryNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(j => new { j.CompanyId, j.EntryNumber }).IsUnique();
        builder.Property(j => j.EntryDate).IsRequired();
        builder.Property(j => j.Description).HasMaxLength(1000);
        builder.Property(j => j.Reference).HasMaxLength(200);
        builder.Property(j => j.EntryType).HasConversion<int>().IsRequired();
        builder.Property(j => j.SourceDocumentType).HasConversion<int>();
        builder.Property(j => j.Status).HasConversion<int>().HasDefaultValue(JournalEntryStatus.Draft);
        builder.Property(j => j.TotalDebit).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(j => j.TotalCredit).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(j => j.CurrencyId).IsRequired();
        builder.Property(j => j.ExchangeRate).HasColumnType("decimal(19,8)").HasDefaultValue(1m);
        builder.Property(j => j.IsReversing).HasDefaultValue(false);
        builder.Property(j => j.SourceModuleType).HasMaxLength(100);
        builder.HasOne(j => j.Company).WithMany().HasForeignKey(j => j.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(j => j.Site).WithMany().HasForeignKey(j => j.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(j => j.FiscalPeriod).WithMany(p => p.JournalEntries).HasForeignKey(j => j.FiscalPeriodId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(j => j.Currency).WithMany().HasForeignKey(j => j.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(j => j.ReversedEntry).WithMany().HasForeignKey(j => j.ReversedEntryId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class JournalEntryLineConfiguration : IEntityTypeConfiguration<JournalEntryLine>
{
    public void Configure(EntityTypeBuilder<JournalEntryLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.JournalEntryId).IsRequired();
        builder.HasIndex(l => l.JournalEntryId);
        builder.Property(l => l.AccountId).IsRequired();
        builder.HasIndex(l => l.AccountId);
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.Description).HasMaxLength(500);
        builder.Property(l => l.DebitAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.CreditAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.FunctionalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.IsReconciled).HasDefaultValue(false);
        builder.Property(l => l.CompanyId).IsRequired();
        builder.HasIndex(l => l.CompanyId);
        builder.Property(l => l.Reference).HasMaxLength(100);
        builder.HasOne(l => l.JournalEntry).WithMany(j => j.Lines).HasForeignKey(l => l.JournalEntryId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Account).WithMany(a => a.JournalEntryLines).HasForeignKey(l => l.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        // External controlling identities remain opaque scalars; owner projections authorize future posting.
        builder.HasIndex(l => l.CostCenterId);
        builder.HasIndex(l => l.ProfitCenterId);
        builder.HasIndex(l => l.InternalOrderId);
        builder.HasOne(l => l.DimensionSet).WithMany(d => d.JournalEntryLines).HasForeignKey(l => l.DimensionSetId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AccountSegmentConfiguration : IEntityTypeConfiguration<AccountSegment>
{
    public void Configure(EntityTypeBuilder<AccountSegment> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.CompanyId).IsRequired();
        builder.HasIndex(s => new { s.CompanyId, s.Position }).IsUnique();
        builder.Property(s => s.Position).IsRequired();
        builder.Property(s => s.Name).IsRequired().HasMaxLength(100);
        builder.Property(s => s.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(s => new { s.CompanyId, s.Code }).IsUnique();
        builder.Property(s => s.Length).HasDefaultValue(4);
        builder.Property(s => s.Separator).HasMaxLength(1);
        builder.Property(s => s.IsRequired).HasDefaultValue(true);
        builder.Property(s => s.IsActive).HasDefaultValue(true);
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class DimensionSetConfiguration : IEntityTypeConfiguration<DimensionSet>
{
    public void Configure(EntityTypeBuilder<DimensionSet> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(d => d.CompanyId).IsRequired();
        builder.Property(d => d.Name).HasMaxLength(200);
        builder.Property(d => d.DimensionHash).IsRequired().HasMaxLength(64);
        builder.HasIndex(d => d.DimensionHash);
        builder.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class DimensionSetEntryConfiguration : IEntityTypeConfiguration<DimensionSetEntry>
{
    public void Configure(EntityTypeBuilder<DimensionSetEntry> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(e => e.DimensionSetId).IsRequired();
        builder.HasIndex(e => e.DimensionSetId);
        builder.Property(e => e.FinancialDimensionId).IsRequired();
        builder.Property(e => e.FreeTextValue).HasMaxLength(200);
        builder.HasOne(e => e.DimensionSet).WithMany(d => d.Entries).HasForeignKey(e => e.DimensionSetId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(e => e.FinancialDimension).WithMany(d => d.DimensionSetEntries).HasForeignKey(e => e.FinancialDimensionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.FinancialDimensionValue).WithMany(v => v.DimensionSetEntries).HasForeignKey(e => e.FinancialDimensionValueId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class FinancialDimensionConfiguration : IEntityTypeConfiguration<FinancialDimension>
{
    public void Configure(EntityTypeBuilder<FinancialDimension> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(d => d.CompanyId).IsRequired();
        builder.HasIndex(d => new { d.CompanyId, d.Code }).IsUnique();
        builder.Property(d => d.Code).IsRequired().HasMaxLength(50);
        builder.Property(d => d.Name).IsRequired().HasMaxLength(200);
        builder.Property(d => d.Description).HasMaxLength(500);
        builder.Property(d => d.IsRequired).HasDefaultValue(false);
        builder.Property(d => d.AllowFreeTextValues).HasDefaultValue(false);
        builder.Property(d => d.IsActive).HasDefaultValue(true);
        builder.Property(d => d.SortOrder).HasDefaultValue(0);
        builder.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class FinancialDimensionValueConfiguration : IEntityTypeConfiguration<FinancialDimensionValue>
{
    public void Configure(EntityTypeBuilder<FinancialDimensionValue> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(v => v.FinancialDimensionId).IsRequired();
        builder.HasIndex(v => v.FinancialDimensionId);
        builder.Property(v => v.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(v => new { v.FinancialDimensionId, v.Code }).IsUnique();
        builder.Property(v => v.Name).IsRequired().HasMaxLength(200);
        builder.Property(v => v.Description).HasMaxLength(500);
        builder.Property(v => v.Level).HasDefaultValue(0);
        builder.Property(v => v.HierarchyPath).HasMaxLength(500);
        builder.Property(v => v.IsActive).HasDefaultValue(true);
        builder.Property(v => v.SortOrder).HasDefaultValue(0);
        builder.HasOne(v => v.FinancialDimension).WithMany(d => d.Values).HasForeignKey(v => v.FinancialDimensionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(v => v.ParentValue).WithMany(v => v.ChildValues).HasForeignKey(v => v.ParentValueId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ClosingChecklistConfiguration : IEntityTypeConfiguration<ClosingChecklist>
{
    public void Configure(EntityTypeBuilder<ClosingChecklist> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.HasIndex(c => new { c.CompanyId, c.Code }).IsUnique();
        builder.Property(c => c.Code).IsRequired().HasMaxLength(50);
        builder.Property(c => c.Name).IsRequired().HasMaxLength(200);
        builder.Property(c => c.Description).HasMaxLength(500);
        builder.Property(c => c.ChecklistType).HasConversion<int>().HasDefaultValue(ClosingChecklistType.MonthEnd);
        builder.Property(c => c.IsActive).HasDefaultValue(true);
        builder.Property(c => c.SortOrder).HasDefaultValue(0);
        builder.Property(c => c.Notes).HasMaxLength(1000);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ClosingChecklistInstanceConfiguration : IEntityTypeConfiguration<ClosingChecklistInstance>
{
    public void Configure(EntityTypeBuilder<ClosingChecklistInstance> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(i => i.ClosingChecklistId).IsRequired();
        builder.HasIndex(i => i.ClosingChecklistId);
        builder.Property(i => i.FiscalPeriodId).IsRequired();
        builder.HasIndex(i => i.FiscalPeriodId);
        builder.Property(i => i.InstanceNumber).IsRequired().HasMaxLength(50);
        builder.Property(i => i.Status).HasConversion<int>().HasDefaultValue(ClosingChecklistInstanceStatus.NotStarted);
        builder.Property(i => i.TotalTasks).HasDefaultValue(0);
        builder.Property(i => i.CompletedTasks).HasDefaultValue(0);
        builder.Property(i => i.OverdueTasks).HasDefaultValue(0);
        builder.Ignore(i => i.CompletionPercent);
        builder.Property(i => i.Notes).HasMaxLength(1000);
        builder.HasOne(i => i.ClosingChecklist).WithMany(c => c.Instances).HasForeignKey(i => i.ClosingChecklistId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.FiscalPeriod).WithMany().HasForeignKey(i => i.FiscalPeriodId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ClosingTaskConfiguration : IEntityTypeConfiguration<ClosingTask>
{
    public void Configure(EntityTypeBuilder<ClosingTask> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.ClosingChecklistId).IsRequired();
        builder.HasIndex(t => t.ClosingChecklistId);
        builder.Property(t => t.Sequence).IsRequired();
        builder.Property(t => t.Name).IsRequired().HasMaxLength(200);
        builder.Property(t => t.Description).HasMaxLength(500);
        builder.Property(t => t.ResponsibleRole).HasMaxLength(100);
        builder.Property(t => t.EstimatedMinutes).HasDefaultValue(0);
        builder.Property(t => t.Status).HasConversion<int>().HasDefaultValue(ClosingTaskStatus.Pending);
        builder.Property(t => t.CompletionNotes).HasMaxLength(1000);
        builder.Property(t => t.IsBlocking).HasDefaultValue(false);
        builder.Property(t => t.DependencyExpression).HasMaxLength(500);
        builder.HasOne(t => t.ClosingChecklist).WithMany(c => c.Tasks).HasForeignKey(t => t.ClosingChecklistId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(t => t.ClosingChecklistInstance).WithMany(i => i.TaskRuns).HasForeignKey(t => t.ClosingChecklistInstanceId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.ParentTask).WithMany(t => t.ChildTasks).HasForeignKey(t => t.ParentTaskId).OnDelete(DeleteBehavior.Restrict);
    }
}