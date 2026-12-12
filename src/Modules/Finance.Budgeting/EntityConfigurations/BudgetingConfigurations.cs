using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Finance.Budgeting.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;

public class BudgetVersionConfiguration : IEntityTypeConfiguration<BudgetVersion>
{
    public void Configure(EntityTypeBuilder<BudgetVersion> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(v => v.CompanyId).IsRequired();
        builder.HasIndex(v => v.CompanyId);
        builder.Property(v => v.FiscalYearId).IsRequired();
        builder.HasIndex(v => v.FiscalYearId);
        builder.Property(v => v.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(v => new { v.CompanyId, v.Code }).IsUnique();
        builder.Property(v => v.Name).IsRequired().HasMaxLength(200);
        builder.Property(v => v.Description).HasMaxLength(500);
        builder.Property(v => v.VersionType).HasConversion<int>().IsRequired();
        builder.Property(v => v.Status).HasConversion<int>().HasDefaultValue(BudgetVersionStatus.Draft);
        builder.Property(v => v.IsActive).HasDefaultValue(false);
        builder.Property(v => v.CurrencyId).IsRequired();
        builder.Property(v => v.Notes).HasMaxLength(1000);
        builder.HasOne(v => v.Company).WithMany().HasForeignKey(v => v.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(v => v.FiscalYear).WithMany().HasForeignKey(v => v.FiscalYearId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(v => v.Currency).WithMany().HasForeignKey(v => v.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class BudgetConfiguration : IEntityTypeConfiguration<Budget>
{
    public void Configure(EntityTypeBuilder<Budget> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(b => b.BudgetVersionId).IsRequired();
        builder.HasIndex(b => b.BudgetVersionId);
        builder.Property(b => b.AccountId).IsRequired();
        builder.Property(b => b.CostCenterId);
        builder.Property(b => b.ProfitCenterId);
        builder.Property(b => b.SiteId);
        builder.Property(b => b.AnnualAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(b => b.Notes).HasMaxLength(1000);
        builder.HasOne(b => b.BudgetVersion).WithMany(v => v.Budgets).HasForeignKey(b => b.BudgetVersionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(b => b.Account).WithMany().HasForeignKey(b => b.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.CostCenter).WithMany().HasForeignKey(b => b.CostCenterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.ProfitCenter).WithMany().HasForeignKey(b => b.ProfitCenterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.Site).WithMany().HasForeignKey(b => b.SiteId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class BudgetLineConfiguration : IEntityTypeConfiguration<BudgetLine>
{
    public void Configure(EntityTypeBuilder<BudgetLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.BudgetId).IsRequired();
        builder.HasIndex(l => l.BudgetId);
        builder.Property(l => l.FiscalPeriodId).IsRequired();
        builder.HasIndex(l => l.FiscalPeriodId);
        builder.Property(l => l.Amount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.Notes).HasMaxLength(500);
        builder.HasOne(l => l.Budget).WithMany(b => b.Lines).HasForeignKey(l => l.BudgetId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.FiscalPeriod).WithMany().HasForeignKey(l => l.FiscalPeriodId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class BudgetTransferConfiguration : IEntityTypeConfiguration<BudgetTransfer>
{
    public void Configure(EntityTypeBuilder<BudgetTransfer> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.CompanyId).IsRequired();
        builder.HasIndex(t => t.CompanyId);
        builder.Property(t => t.BudgetVersionId).IsRequired();
        builder.HasIndex(t => t.BudgetVersionId);
        builder.Property(t => t.TransferNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(t => new { t.CompanyId, t.TransferNumber }).IsUnique();
        builder.Property(t => t.TransferDate).IsRequired();
        builder.Property(t => t.Description).HasMaxLength(500);
        builder.Property(t => t.FromAccountId).IsRequired();
        builder.Property(t => t.ToAccountId).IsRequired();
        builder.Property(t => t.FromFiscalPeriodId).IsRequired();
        builder.Property(t => t.ToFiscalPeriodId).IsRequired();
        builder.Property(t => t.Amount).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(t => t.Status).HasConversion<int>().HasDefaultValue(BudgetTransferStatus.Draft);
        builder.Property(t => t.Notes).HasMaxLength(1000);
        builder.HasOne(t => t.Company).WithMany().HasForeignKey(t => t.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.BudgetVersion).WithMany().HasForeignKey(t => t.BudgetVersionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.FromAccount).WithMany().HasForeignKey(t => t.FromAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.ToAccount).WithMany().HasForeignKey(t => t.ToAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.FromCostCenter).WithMany().HasForeignKey(t => t.FromCostCenterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.ToCostCenter).WithMany().HasForeignKey(t => t.ToCostCenterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.FromFiscalPeriod).WithMany().HasForeignKey(t => t.FromFiscalPeriodId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.ToFiscalPeriod).WithMany().HasForeignKey(t => t.ToFiscalPeriodId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class BudgetScenarioConfiguration : IEntityTypeConfiguration<BudgetScenario>
{
    public void Configure(EntityTypeBuilder<BudgetScenario> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.CompanyId).IsRequired();
        builder.HasIndex(s => s.CompanyId);
        builder.Property(s => s.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(s => new { s.CompanyId, s.Code }).IsUnique();
        builder.Property(s => s.Name).IsRequired().HasMaxLength(200);
        builder.Property(s => s.Description).HasMaxLength(500);
        builder.Property(s => s.ScenarioType).HasConversion<int>().IsRequired();
        builder.Property(s => s.AdjustmentPercent).HasColumnType("decimal(7,4)");
        builder.Property(s => s.IsActive).HasDefaultValue(true);
        builder.Property(s => s.Notes).HasMaxLength(1000);
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.BaseBudgetVersion).WithMany().HasForeignKey(s => s.BaseBudgetVersionId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class BudgetScenarioLineConfiguration : IEntityTypeConfiguration<BudgetScenarioLine>
{
    public void Configure(EntityTypeBuilder<BudgetScenarioLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.BudgetScenarioId).IsRequired();
        builder.HasIndex(l => l.BudgetScenarioId);
        builder.Property(l => l.AccountId).IsRequired();
        builder.Property(l => l.OriginalAmount).HasColumnType("decimal(19,4)");
        builder.Property(l => l.AdjustedAmount).HasColumnType("decimal(19,4)");
        builder.Ignore(l => l.Variance);
        builder.Property(l => l.Notes).HasMaxLength(500);
        builder.HasOne(l => l.BudgetScenario).WithMany(s => s.Lines).HasForeignKey(l => l.BudgetScenarioId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Account).WithMany().HasForeignKey(l => l.AccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class BudgetControlRuleConfiguration : IEntityTypeConfiguration<BudgetControlRule>
{
    public void Configure(EntityTypeBuilder<BudgetControlRule> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.BudgetVersionId).IsRequired();
        builder.HasIndex(r => r.BudgetVersionId);
        builder.Property(r => r.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.Code }).IsUnique();
        builder.Property(r => r.Name).IsRequired().HasMaxLength(200);
        builder.Property(r => r.ControlAction).HasConversion<int>().HasDefaultValue(BudgetControlAction.Warn);
        builder.Property(r => r.TolerancePercent).HasColumnType("decimal(5,2)");
        builder.Property(r => r.AbsoluteTolerance).HasColumnType("decimal(19,4)");
        builder.Property(r => r.AccountRangeFrom).HasMaxLength(50);
        builder.Property(r => r.AccountRangeTo).HasMaxLength(50);
        builder.Property(r => r.Priority).HasDefaultValue(0);
        builder.Property(r => r.IsActive).HasDefaultValue(true);
        builder.Property(r => r.ValidFrom).IsRequired();
        builder.Property(r => r.Notes).HasMaxLength(1000);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.BudgetVersion).WithMany().HasForeignKey(r => r.BudgetVersionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.CostCenter).WithMany().HasForeignKey(r => r.CostCenterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.ProfitCenter).WithMany().HasForeignKey(r => r.ProfitCenterId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class BudgetReservationConfiguration : IEntityTypeConfiguration<BudgetReservation>
{
    public void Configure(EntityTypeBuilder<BudgetReservation> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.ReservationNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.ReservationNumber }).IsUnique();
        builder.Property(r => r.ReservationDate).IsRequired();
        builder.Property(r => r.ReservationType).HasConversion<int>().IsRequired();
        builder.Property(r => r.AccountId).IsRequired();
        builder.Property(r => r.Amount).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(r => r.ReleasedAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Ignore(r => r.RemainingAmount);
        builder.Property(r => r.CurrencyId).IsRequired();
        builder.Property(r => r.SourceDocumentType).HasMaxLength(50);
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(BudgetReservationStatus.Active);
        builder.Property(r => r.Notes).HasMaxLength(1000);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.BudgetControlRule).WithMany(c => c.Reservations).HasForeignKey(r => r.BudgetControlRuleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.Account).WithMany().HasForeignKey(r => r.AccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.CostCenter).WithMany().HasForeignKey(r => r.CostCenterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.ProfitCenter).WithMany().HasForeignKey(r => r.ProfitCenterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.Currency).WithMany().HasForeignKey(r => r.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}