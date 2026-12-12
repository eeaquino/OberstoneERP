using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Finance.Controlling.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;

public class CostCenterConfiguration : IEntityTypeConfiguration<CostCenter>
{
    public void Configure(EntityTypeBuilder<CostCenter> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.HasIndex(c => c.CompanyId);
        builder.Property(c => c.SiteId);
        builder.Property(c => c.ParentCostCenterId);
        builder.Property(c => c.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => new { c.TenantId, c.CompanyId, c.Code }).IsUnique();
        builder.Property(c => c.Name).IsRequired().HasMaxLength(200);
        builder.Property(c => c.Description).HasMaxLength(500);
        builder.Property(c => c.CostCenterType).HasConversion<int>().IsRequired();
        builder.Property(c => c.Level).HasDefaultValue(0);
        builder.Property(c => c.HierarchyPath).HasMaxLength(500);
        builder.Property(c => c.ManagerId);
        builder.Property(c => c.BudgetAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.ActualAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.IsActive).HasDefaultValue(true);
        builder.Property(c => c.AllowPosting).HasDefaultValue(true);
        builder.Property(c => c.SortOrder).HasDefaultValue(0);
        builder.HasOne(c => c.ParentCostCenter).WithMany(c => c.ChildCostCenters).HasForeignKey(c => c.ParentCostCenterId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CostElementConfiguration : IEntityTypeConfiguration<CostElement>
{
    public void Configure(EntityTypeBuilder<CostElement> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(e => e.CompanyId).IsRequired();
        builder.HasIndex(e => e.CompanyId);
        builder.Property(e => e.ParentCostElementId);
        builder.Property(e => e.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(e => new { e.CompanyId, e.Code }).IsUnique();
        builder.Property(e => e.Name).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Description).HasMaxLength(500);
        builder.Property(e => e.Category).HasConversion<int>().IsRequired();
        builder.Property(e => e.CostElementType).HasConversion<int>().IsRequired();
        builder.Property(e => e.LinkedAccountId);
        builder.Property(e => e.Level).HasDefaultValue(0);
        builder.Property(e => e.HierarchyPath).HasMaxLength(500);
        builder.Property(e => e.IsActive).HasDefaultValue(true);
        builder.Property(e => e.SortOrder).HasDefaultValue(0);
        builder.HasOne(e => e.ParentCostElement).WithMany(e => e.ChildCostElements).HasForeignKey(e => e.ParentCostElementId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ProfitCenterConfiguration : IEntityTypeConfiguration<ProfitCenter>
{
    public void Configure(EntityTypeBuilder<ProfitCenter> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.HasIndex(p => p.CompanyId);
        builder.Property(p => p.SiteId);
        builder.Property(p => p.ParentProfitCenterId);
        builder.Property(p => p.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(p => new { p.TenantId, p.CompanyId, p.Code }).IsUnique();
        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Description).HasMaxLength(500);
        builder.Property(p => p.Level).HasDefaultValue(0);
        builder.Property(p => p.HierarchyPath).HasMaxLength(500);
        builder.Property(p => p.ManagerId);
        builder.Property(p => p.RevenueTarget).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(p => p.ActualRevenue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(p => p.CostTarget).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(p => p.ActualCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Ignore(p => p.Profit);
        builder.Property(p => p.IsActive).HasDefaultValue(true);
        builder.Property(p => p.AllowPosting).HasDefaultValue(true);
        builder.Property(p => p.SortOrder).HasDefaultValue(0);
        builder.HasOne(p => p.ParentProfitCenter).WithMany(p => p.ChildProfitCenters).HasForeignKey(p => p.ParentProfitCenterId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class InternalOrderConfiguration : IEntityTypeConfiguration<InternalOrder>
{
    public void Configure(EntityTypeBuilder<InternalOrder> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(o => o.CompanyId).IsRequired();
        builder.HasIndex(o => o.CompanyId);
        builder.Property(o => o.SiteId);
        builder.Property(o => o.OrderNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(o => new { o.TenantId, o.CompanyId, o.OrderNumber }).IsUnique();
        builder.Property(o => o.Name).IsRequired().HasMaxLength(200);
        builder.Property(o => o.Description).HasMaxLength(500);
        builder.Property(o => o.OrderType).HasConversion<int>().IsRequired();
        builder.Property(o => o.Category).HasMaxLength(100);
        builder.Property(o => o.ResponsibleCostCenterId);
        builder.Property(o => o.ManagerId);
        builder.Property(o => o.CurrencyId).IsRequired();
        builder.Property(o => o.PlannedCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.ActualCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.CommittedCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Ignore(o => o.AvailableBudget);
        builder.Property(o => o.PlannedRevenue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.ActualRevenue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.Status).HasConversion<int>().HasDefaultValue(InternalOrderStatus.Created);
        builder.Property(o => o.AllowPosting).HasDefaultValue(true);
        builder.Property(o => o.BudgetControlEnabled).HasDefaultValue(true);
        builder.Property(o => o.SettlementPercent).HasColumnType("decimal(5,2)").HasDefaultValue(100m);
        builder.Property(o => o.Notes).HasMaxLength(1000);
        builder.HasOne(o => o.ResponsibleCostCenter).WithMany().HasForeignKey(o => o.ResponsibleCostCenterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(o => o.SettlementCostCenter).WithMany().HasForeignKey(o => o.SettlementCostCenterId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ItemCostConfiguration : IEntityTypeConfiguration<ItemCost>
{
    public void Configure(EntityTypeBuilder<ItemCost> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.HasIndex(c => c.CompanyId);
        builder.Property(c => c.SiteId);
        builder.Property(c => c.ItemCode).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => new { c.CompanyId, c.ItemCode, c.SiteId }).IsUnique();
        builder.Property(c => c.ItemDescription).HasMaxLength(200);
        builder.Property(c => c.CostingMethod).HasConversion<int>().IsRequired();
        builder.Property(c => c.CurrencyId).IsRequired();
        builder.Property(c => c.StandardCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.PendingStandardCost).HasColumnType("decimal(19,4)");
        builder.Property(c => c.AverageCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.LastPurchasePrice).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.QuantityOnHand).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.TotalInventoryValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.StandardMaterialCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.StandardLaborCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.StandardOverheadCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.StandardOutsideProcessingCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.IsActive).HasDefaultValue(true);
    }
}

public class ItemCostHistoryConfiguration : IEntityTypeConfiguration<ItemCostHistory>
{
    public void Configure(EntityTypeBuilder<ItemCostHistory> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(h => h.ItemCostId).IsRequired();
        builder.HasIndex(h => h.ItemCostId);
        builder.Property(h => h.ChangeDate).IsRequired();
        builder.Property(h => h.ChangeType).HasConversion<int>().IsRequired();
        builder.Property(h => h.ChangeReason).HasMaxLength(500);
        builder.Property(h => h.PreviousStandardCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(h => h.NewStandardCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(h => h.PreviousAverageCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(h => h.NewAverageCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(h => h.QuantityOnHand).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(h => h.RevaluationAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(h => h.SourceType).HasConversion<int>();
        builder.Property(h => h.SourceDocumentNumber).HasMaxLength(50);
        builder.Property(h => h.Notes).HasMaxLength(1000);
        builder.HasOne(h => h.ItemCost).WithMany(c => c.CostHistory).HasForeignKey(h => h.ItemCostId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ActivityTypeConfiguration : IEntityTypeConfiguration<ActivityType>
{
    public void Configure(EntityTypeBuilder<ActivityType> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(a => a.CompanyId).IsRequired();
        builder.HasIndex(a => a.CompanyId);
        builder.Property(a => a.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(a => new { a.CompanyId, a.Code }).IsUnique();
        builder.Property(a => a.Name).IsRequired().HasMaxLength(200);
        builder.Property(a => a.Description).HasMaxLength(500);
        builder.Property(a => a.UnitOfMeasure).IsRequired().HasMaxLength(50);
        builder.Property(a => a.RatePerUnit).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(a => a.CostElementId).IsRequired();
        builder.Property(a => a.CostCenterId);
        builder.Property(a => a.IsActive).HasDefaultValue(true);
        builder.Property(a => a.SortOrder).HasDefaultValue(0);
        builder.HasOne(a => a.CostElement).WithMany().HasForeignKey(a => a.CostElementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.CostCenter).WithMany().HasForeignKey(a => a.CostCenterId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AllocationCycleConfiguration : IEntityTypeConfiguration<AllocationCycle>
{
    public void Configure(EntityTypeBuilder<AllocationCycle> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(a => a.CompanyId).IsRequired();
        builder.HasIndex(a => a.CompanyId);
        builder.Property(a => a.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(a => new { a.CompanyId, a.Code }).IsUnique();
        builder.Property(a => a.Name).IsRequired().HasMaxLength(200);
        builder.Property(a => a.Description).HasMaxLength(500);
        builder.Property(a => a.Status).HasConversion<int>().HasDefaultValue(AllocationCycleStatus.Active);
        builder.Property(a => a.IsActive).HasDefaultValue(true);
        builder.Property(a => a.Notes).HasMaxLength(1000);
    }
}

public class CostAllocationRuleConfiguration : IEntityTypeConfiguration<CostAllocationRule>
{
    public void Configure(EntityTypeBuilder<CostAllocationRule> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.AllocationCycleId);
        builder.Property(r => r.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.Code }).IsUnique();
        builder.Property(r => r.Name).IsRequired().HasMaxLength(200);
        builder.Property(r => r.Description).HasMaxLength(500);
        builder.Property(r => r.AllocationMethod).HasConversion<int>().IsRequired();
        builder.Property(r => r.SourceCostCenterId).IsRequired();
        builder.Property(r => r.SourceCostElementId).IsRequired();
        builder.Property(r => r.StatisticalKeyFigureId);
        builder.Property(r => r.FixedPercentage).HasColumnType("decimal(5,2)").HasDefaultValue(100m);
        builder.Property(r => r.IsRecurring).HasDefaultValue(false);
        builder.Property(r => r.Frequency).HasConversion<int>().HasDefaultValue(RecurrenceFrequency.Monthly);
        builder.Property(r => r.Sequence).HasDefaultValue(0);
        builder.Property(r => r.IsActive).HasDefaultValue(true);
        builder.Property(r => r.Notes).HasMaxLength(1000);
        builder.HasOne(r => r.AllocationCycle).WithMany(c => c.Rules).HasForeignKey(r => r.AllocationCycleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.SourceCostCenter).WithMany().HasForeignKey(r => r.SourceCostCenterId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.SourceCostElement).WithMany().HasForeignKey(r => r.SourceCostElementId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.StatisticalKeyFigure).WithMany().HasForeignKey(r => r.StatisticalKeyFigureId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CostAllocationTargetConfiguration : IEntityTypeConfiguration<CostAllocationTarget>
{
    public void Configure(EntityTypeBuilder<CostAllocationTarget> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.CostAllocationRuleId).IsRequired();
        builder.HasIndex(t => t.CostAllocationRuleId);
        builder.Property(t => t.TargetCostCenterId).IsRequired();
        builder.Property(t => t.AllocationPercentage).HasColumnType("decimal(5,2)").HasDefaultValue(100m);
        builder.Property(t => t.FixedAmount).HasColumnType("decimal(19,4)");
        builder.Property(t => t.Notes).HasMaxLength(500);
        builder.HasOne(t => t.CostAllocationRule).WithMany(r => r.Targets).HasForeignKey(t => t.CostAllocationRuleId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(t => t.TargetCostCenter).WithMany().HasForeignKey(t => t.TargetCostCenterId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CostAllocationRunConfiguration : IEntityTypeConfiguration<CostAllocationRun>
{
    public void Configure(EntityTypeBuilder<CostAllocationRun> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.CostAllocationRuleId);
        builder.Property(r => r.AllocationCycleId);
        builder.Property(r => r.RunNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.RunNumber }).IsUnique();
        builder.Property(r => r.RunDate).IsRequired();
        builder.Property(r => r.FiscalPeriodId).IsRequired();
        builder.Property(r => r.TotalAllocatedAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.TargetCount).HasDefaultValue(0);
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(CostAllocationRunStatus.Completed);
        builder.Property(r => r.ErrorMessage).HasMaxLength(2000);
        builder.Property(r => r.Notes).HasMaxLength(1000);
        builder.HasOne(r => r.CostAllocationRule).WithMany(c => c.Runs).HasForeignKey(r => r.CostAllocationRuleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.AllocationCycle).WithMany(c => c.Runs).HasForeignKey(r => r.AllocationCycleId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CostingVersionConfiguration : IEntityTypeConfiguration<CostingVersion>
{
    public void Configure(EntityTypeBuilder<CostingVersion> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(v => v.CompanyId).IsRequired();
        builder.HasIndex(v => v.CompanyId);
        builder.Property(v => v.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(v => new { v.CompanyId, v.Code }).IsUnique();
        builder.Property(v => v.Name).IsRequired().HasMaxLength(200);
        builder.Property(v => v.Description).HasMaxLength(500);
        builder.Property(v => v.VersionType).HasConversion<int>().IsRequired();
        builder.Property(v => v.CostingMethod).HasConversion<int>().HasDefaultValue(CostingMethod.StandardCosting);
        builder.Property(v => v.IsCurrent).HasDefaultValue(false);
        builder.Property(v => v.IsLocked).HasDefaultValue(false);
        builder.Property(v => v.IsActive).HasDefaultValue(true);
    }
}

public class OverheadRateConfiguration : IEntityTypeConfiguration<OverheadRate>
{
    public void Configure(EntityTypeBuilder<OverheadRate> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(o => o.CompanyId).IsRequired();
        builder.HasIndex(o => o.CompanyId);
        builder.Property(o => o.Code).IsRequired().HasMaxLength(50);
        builder.Property(o => o.Name).IsRequired().HasMaxLength(200);
        builder.Property(o => o.RateValue).HasColumnType("decimal(7,4)").HasDefaultValue(0m);
        builder.Property(o => o.IsActive).HasDefaultValue(true);
    }
}

public class StatisticalKeyFigureConfiguration : IEntityTypeConfiguration<StatisticalKeyFigure>
{
    public void Configure(EntityTypeBuilder<StatisticalKeyFigure> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.CompanyId).IsRequired();
        builder.HasIndex(s => s.CompanyId);
        builder.Property(s => s.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(s => new { s.CompanyId, s.Code }).IsUnique();
        builder.Property(s => s.Name).IsRequired().HasMaxLength(200);
        builder.Property(s => s.Description).HasMaxLength(500);
        builder.Property(s => s.UnitOfMeasure).HasMaxLength(50);
        builder.Property(s => s.IsActive).HasDefaultValue(true);
    }
}

public class StatisticalKeyFigureValueConfiguration : IEntityTypeConfiguration<StatisticalKeyFigureValue>
{
    public void Configure(EntityTypeBuilder<StatisticalKeyFigureValue> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(v => v.StatisticalKeyFigureId).IsRequired();
        builder.HasIndex(v => v.StatisticalKeyFigureId);
        builder.Property(v => v.FiscalPeriodId).IsRequired();
        builder.Property(v => v.Value).HasColumnType("decimal(19,4)").IsRequired();
        builder.HasOne(v => v.StatisticalKeyFigure).WithMany().HasForeignKey(v => v.StatisticalKeyFigureId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class VarianceConfiguration : IEntityTypeConfiguration<Variance>
{
    public void Configure(EntityTypeBuilder<Variance> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(v => v.CompanyId).IsRequired();
        builder.HasIndex(v => v.CompanyId);
        builder.Property(v => v.VarianceType).HasConversion<int>().IsRequired();
        builder.Property(v => v.VarianceAmount).HasColumnType("decimal(19,4)").IsRequired();
    }
}