using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Finance.FixedAssets.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;

public class DepreciationMethodConfiguration : IEntityTypeConfiguration<DepreciationMethod>
{
    public void Configure(EntityTypeBuilder<DepreciationMethod> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(m => m.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(m => new { m.TenantId, m.Code }).IsUnique();
        builder.Property(m => m.Name).IsRequired().HasMaxLength(100);
        builder.Property(m => m.Description).HasMaxLength(500);
        builder.Property(m => m.DepreciationType).HasConversion<int>().IsRequired();
        builder.Property(m => m.IsActive).HasDefaultValue(true);
    }
}

public class AssetCategoryConfiguration : IEntityTypeConfiguration<AssetCategory>
{
    public void Configure(EntityTypeBuilder<AssetCategory> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.HasIndex(c => c.CompanyId);
        builder.Property(c => c.ParentCategoryId);
        builder.Property(c => c.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => new { c.CompanyId, c.Code }).IsUnique();
        builder.Property(c => c.Name).IsRequired().HasMaxLength(200);
        builder.Property(c => c.Description).HasMaxLength(500);
        builder.Property(c => c.DefaultUsefulLifeMonths).IsRequired();
        builder.Property(c => c.DefaultSalvageValuePercent).HasColumnType("decimal(5,2)").HasDefaultValue(0m);
        builder.Property(c => c.DefaultDepreciationMethodId);
        builder.Property(c => c.AssetAccountId).IsRequired();
        builder.Property(c => c.AccumulatedDepreciationAccountId).IsRequired();
        builder.Property(c => c.DepreciationExpenseAccountId).IsRequired();
        builder.Property(c => c.IsActive).HasDefaultValue(true);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.ParentCategory).WithMany(c => c.ChildCategories).HasForeignKey(c => c.ParentCategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.DefaultDepreciationMethod).WithMany(m => m.AssetCategories).HasForeignKey(c => c.DefaultDepreciationMethodId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.AssetAccount).WithMany().HasForeignKey(c => c.AssetAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.AccumulatedDepreciationAccount).WithMany().HasForeignKey(c => c.AccumulatedDepreciationAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.DepreciationExpenseAccount).WithMany().HasForeignKey(c => c.DepreciationExpenseAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AssetConfiguration : IEntityTypeConfiguration<Asset>
{
    public void Configure(EntityTypeBuilder<Asset> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(a => a.CompanyId).IsRequired();
        builder.HasIndex(a => a.CompanyId);
        builder.Property(a => a.SiteId);
        builder.Property(a => a.AssetCategoryId).IsRequired();
        builder.Property(a => a.AssetNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(a => new { a.CompanyId, a.AssetNumber }).IsUnique();
        builder.Property(a => a.Name).IsRequired().HasMaxLength(200);
        builder.Property(a => a.Description).HasMaxLength(500);
        builder.Property(a => a.SerialNumber).HasMaxLength(50);
        builder.Property(a => a.ModelNumber).HasMaxLength(50);
        builder.Property(a => a.Manufacturer).HasMaxLength(200);
        builder.Property(a => a.Location).HasMaxLength(200);
        builder.Property(a => a.CostCenterId);
        builder.Property(a => a.AcquisitionDate).IsRequired();
        builder.Property(a => a.AcquisitionCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(a => a.BookValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(a => a.SalvageValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(a => a.AccumulatedDepreciation).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(a => a.UsefulLifeMonths).IsRequired();
        builder.Property(a => a.RemainingLifeMonths).IsRequired();
        builder.Property(a => a.DepreciationMethodId).IsRequired();
        builder.Property(a => a.MonthlyDepreciation).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(a => a.Status).HasConversion<int>().HasDefaultValue(AssetStatus.Active);
        builder.Property(a => a.CurrencyId).IsRequired();
        builder.Property(a => a.VendorId);
        builder.Property(a => a.PurchaseOrderNumber).HasMaxLength(100);
        builder.Property(a => a.InvoiceNumber).HasMaxLength(100);
        builder.Property(a => a.InsurancePolicyNumber).HasMaxLength(50);
        builder.Property(a => a.Notes).HasMaxLength(2000);
        builder.HasOne(a => a.Company).WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Site).WithMany().HasForeignKey(a => a.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.AssetCategory).WithMany(c => c.Assets).HasForeignKey(a => a.AssetCategoryId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.DepreciationMethod).WithMany().HasForeignKey(a => a.DepreciationMethodId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Currency).WithMany().HasForeignKey(a => a.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AssetDepreciationConfiguration : IEntityTypeConfiguration<AssetDepreciation>
{
    public void Configure(EntityTypeBuilder<AssetDepreciation> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(d => d.AssetId).IsRequired();
        builder.HasIndex(d => d.AssetId);
        builder.Property(d => d.FiscalPeriodId).IsRequired();
        builder.Property(d => d.DepreciationDate).IsRequired();
        builder.Property(d => d.DepreciationAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(d => d.AccumulatedDepreciation).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(d => d.BookValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(d => d.EntryType).HasConversion<int>().HasDefaultValue(DepreciationEntryType.Normal);
        builder.Property(d => d.Status).HasConversion<int>().HasDefaultValue(DepreciationStatus.Calculated);
        builder.Property(d => d.Notes).HasMaxLength(1000);
        builder.HasOne(d => d.Asset).WithMany(a => a.DepreciationHistory).HasForeignKey(d => d.AssetId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(d => d.FiscalPeriod).WithMany().HasForeignKey(d => d.FiscalPeriodId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AssetDisposalConfiguration : IEntityTypeConfiguration<AssetDisposal>
{
    public void Configure(EntityTypeBuilder<AssetDisposal> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(d => d.CompanyId).IsRequired();
        builder.HasIndex(d => d.CompanyId);
        builder.Property(d => d.AssetId).IsRequired();
        builder.HasIndex(d => d.AssetId);
        builder.Property(d => d.DisposalNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(d => new { d.CompanyId, d.DisposalNumber }).IsUnique();
        builder.Property(d => d.DisposalDate).IsRequired();
        builder.Property(d => d.DisposalType).HasConversion<int>().IsRequired();
        builder.Property(d => d.DisposalReason).HasMaxLength(500);
        builder.Property(d => d.OriginalCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(d => d.AccumulatedDepreciation).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(d => d.BookValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(d => d.DisposalProceeds).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(d => d.DisposalCosts).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Ignore(d => d.NetProceeds);
        builder.Property(d => d.GainLoss).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(d => d.Status).HasConversion<int>().HasDefaultValue(DisposalStatus.Draft);
        builder.Property(d => d.Notes).HasMaxLength(2000);
        builder.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.Asset).WithMany(a => a.Disposals).HasForeignKey(d => d.AssetId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AssetComponentConfiguration : IEntityTypeConfiguration<AssetComponent>
{
    public void Configure(EntityTypeBuilder<AssetComponent> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.HasIndex(c => c.CompanyId);
        builder.Property(c => c.ParentAssetId).IsRequired();
        builder.HasIndex(c => c.ParentAssetId);
        builder.Property(c => c.ComponentNumber).IsRequired().HasMaxLength(50);
        builder.Property(c => c.Name).IsRequired().HasMaxLength(200);
        builder.Property(c => c.Description).HasMaxLength(500);
        builder.Property(c => c.AcquisitionCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.BookValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.SalvageValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.AccumulatedDepreciation).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.UsefulLifeMonths).IsRequired();
        builder.Property(c => c.RemainingLifeMonths).IsRequired();
        builder.Property(c => c.DepreciationMethodId).IsRequired();
        builder.Property(c => c.MonthlyDepreciation).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.Status).HasConversion<int>().HasDefaultValue(AssetComponentStatus.Active);
        builder.Property(c => c.Notes).HasMaxLength(1000);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.ParentAsset).WithMany().HasForeignKey(c => c.ParentAssetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.DepreciationMethod).WithMany().HasForeignKey(c => c.DepreciationMethodId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AssetImpairmentConfiguration : IEntityTypeConfiguration<AssetImpairment>
{
    public void Configure(EntityTypeBuilder<AssetImpairment> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(i => i.CompanyId).IsRequired();
        builder.HasIndex(i => i.CompanyId);
        builder.Property(i => i.AssetId).IsRequired();
        builder.HasIndex(i => i.AssetId);
        builder.Property(i => i.ImpairmentNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(i => new { i.CompanyId, i.ImpairmentNumber }).IsUnique();
        builder.Property(i => i.ImpairmentDate).IsRequired();
        builder.Property(i => i.CarryingValueBefore).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.RecoverableAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Ignore(i => i.ImpairmentLoss);
        builder.Property(i => i.NewCarryingValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.Status).HasConversion<int>().HasDefaultValue(AssetImpairmentStatus.Draft);
        builder.Property(i => i.ImpairmentIndicator).HasMaxLength(200);
        builder.Property(i => i.FairValueLessCosts).HasMaxLength(500);
        builder.Property(i => i.ValueInUse).HasMaxLength(500);
        builder.Property(i => i.Notes).HasMaxLength(2000);
        builder.HasOne(i => i.Company).WithMany().HasForeignKey(i => i.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Asset).WithMany().HasForeignKey(i => i.AssetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.ImpairmentLossAccount).WithMany().HasForeignKey(i => i.ImpairmentLossAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AssetInsuranceConfiguration : IEntityTypeConfiguration<AssetInsurance>
{
    public void Configure(EntityTypeBuilder<AssetInsurance> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(i => i.CompanyId).IsRequired();
        builder.HasIndex(i => i.CompanyId);
        builder.Property(i => i.PolicyNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(i => new { i.CompanyId, i.PolicyNumber }).IsUnique();
        builder.Property(i => i.InsuranceCompany).IsRequired().HasMaxLength(200);
        builder.Property(i => i.AgentName).HasMaxLength(200);
        builder.Property(i => i.AgentContact).HasMaxLength(200);
        builder.Property(i => i.CoverageAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.AnnualPremium).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(i => i.EffectiveDate).IsRequired();
        builder.Property(i => i.DeductibleDescription).HasMaxLength(500);
        builder.Property(i => i.Status).HasConversion<int>().HasDefaultValue(AssetInsuranceStatus.Active);
        builder.Property(i => i.Notes).HasMaxLength(1000);
        builder.HasOne(i => i.Company).WithMany().HasForeignKey(i => i.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Asset).WithMany().HasForeignKey(i => i.AssetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.AssetCategory).WithMany().HasForeignKey(i => i.AssetCategoryId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AssetLeaseConfiguration : IEntityTypeConfiguration<AssetLease>
{
    public void Configure(EntityTypeBuilder<AssetLease> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.HasIndex(l => l.CompanyId);
        builder.Property(l => l.LeaseNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(l => new { l.CompanyId, l.LeaseNumber }).IsUnique();
        builder.Property(l => l.Name).IsRequired().HasMaxLength(200);
        builder.Property(l => l.Description).HasMaxLength(500);
        builder.Property(l => l.LeaseType).HasConversion<int>().IsRequired();
        builder.Property(l => l.Classification).HasConversion<int>().HasDefaultValue(LeaseClassification.OperatingLease);
        builder.Property(l => l.CommencementDate).IsRequired();
        builder.Property(l => l.EndDate).IsRequired();
        builder.Property(l => l.LeaseTermMonths).IsRequired();
        builder.Property(l => l.LeasePayments).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.PaymentFrequency).HasConversion<int>().IsRequired();
        builder.Property(l => l.PaymentAmount).HasColumnType("decimal(19,4)");
        builder.Property(l => l.IncrementalBorrowingRate).HasColumnType("decimal(7,4)");
        builder.Property(l => l.DiscountRate).HasColumnType("decimal(7,4)").HasDefaultValue(0m);
        builder.Property(l => l.RightOfUseAsset).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.LeaseLiability).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.AccumulatedRouDepreciation).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Ignore(l => l.RouBookValue);
        builder.Property(l => l.RouAssetAccountId).IsRequired();
        builder.Property(l => l.LeaseLiabilityAccountId).IsRequired();
        builder.Property(l => l.Status).HasConversion<int>().HasDefaultValue(LeaseStatus.Active);
        builder.Property(l => l.IsShortTermExemption).HasDefaultValue(false);
        builder.Property(l => l.IsLowValueExemption).HasDefaultValue(false);
        builder.Property(l => l.Notes).HasMaxLength(2000);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.RouAssetAccount).WithMany().HasForeignKey(l => l.RouAssetAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.LeaseLiabilityAccount).WithMany().HasForeignKey(l => l.LeaseLiabilityAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AssetLeaseScheduleLineConfiguration : IEntityTypeConfiguration<AssetLeaseScheduleLine>
{
    public void Configure(EntityTypeBuilder<AssetLeaseScheduleLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.AssetLeaseId).IsRequired();
        builder.HasIndex(l => l.AssetLeaseId);
        builder.Property(l => l.PeriodNumber).IsRequired();
        builder.Property(l => l.PaymentDate).IsRequired();
        builder.Property(l => l.LeasePayment).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.InterestExpense).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.PrincipalReduction).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.EndingLiability).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.RouDepreciation).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.EndingRouAsset).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.Status).HasConversion<int>().HasDefaultValue(AssetLeaseScheduleLineStatus.Pending);
        builder.Property(l => l.ActualPaymentAmount).HasColumnType("decimal(19,4)");
        builder.Property(l => l.Notes).HasMaxLength(500);
        builder.HasOne(l => l.AssetLease).WithMany(l => l.Schedule).HasForeignKey(l => l.AssetLeaseId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class AssetMaintenanceScheduleConfiguration : IEntityTypeConfiguration<AssetMaintenanceSchedule>
{
    public void Configure(EntityTypeBuilder<AssetMaintenanceSchedule> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(m => m.CompanyId).IsRequired();
        builder.HasIndex(m => m.CompanyId);
        builder.Property(m => m.AssetId).IsRequired();
        builder.HasIndex(m => m.AssetId);
        builder.Property(m => m.ScheduleNumber).IsRequired().HasMaxLength(50);
        builder.Property(m => m.Name).IsRequired().HasMaxLength(200);
        builder.Property(m => m.MaintenanceType).HasConversion<int>().IsRequired();
        builder.Property(m => m.Description).HasMaxLength(500);
        builder.Property(m => m.ScheduledDate).IsRequired();
        builder.Property(m => m.RecurrencePattern).HasConversion<int>();
        builder.Property(m => m.EstimatedCost).HasColumnType("decimal(19,4)");
        builder.Property(m => m.CurrencyId).IsRequired();
        builder.Property(m => m.ServiceProvider).HasMaxLength(200);
        builder.Property(m => m.Status).HasConversion<int>().HasDefaultValue(AssetMaintenanceScheduleStatus.Planned);
        builder.Property(m => m.ActualCost).HasColumnType("decimal(19,4)");
        builder.Property(m => m.Notes).HasMaxLength(1000);
        builder.HasOne(m => m.Company).WithMany().HasForeignKey(m => m.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(m => m.Asset).WithMany().HasForeignKey(m => m.AssetId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(m => m.Currency).WithMany().HasForeignKey(m => m.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AssetRevaluationConfiguration : IEntityTypeConfiguration<AssetRevaluation>
{
    public void Configure(EntityTypeBuilder<AssetRevaluation> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.AssetId).IsRequired();
        builder.HasIndex(r => r.AssetId);
        builder.Property(r => r.RevaluationNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.RevaluationNumber }).IsUnique();
        builder.Property(r => r.RevaluationDate).IsRequired();
        builder.Property(r => r.PreviousBookValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.PreviousAccumulatedDepreciation).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.NewFairValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Ignore(r => r.RevaluationSurplus);
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(AssetRevaluationStatus.Draft);
        builder.Property(r => r.ValuationMethod).HasMaxLength(200);
        builder.Property(r => r.ValuerName).HasMaxLength(200);
        builder.Property(r => r.Notes).HasMaxLength(2000);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.Asset).WithMany().HasForeignKey(r => r.AssetId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AssetSplitConfiguration : IEntityTypeConfiguration<AssetSplit>
{
    public void Configure(EntityTypeBuilder<AssetSplit> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.CompanyId).IsRequired();
        builder.HasIndex(s => s.CompanyId);
        builder.Property(s => s.SourceAssetId).IsRequired();
        builder.Property(s => s.SplitNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(s => new { s.CompanyId, s.SplitNumber }).IsUnique();
        builder.Property(s => s.SplitDate).IsRequired();
        builder.Property(s => s.NumberOfResultingAssets).IsRequired();
        builder.Property(s => s.SourceAssetBookValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.SourceAccumulatedDepreciation).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.Status).HasConversion<int>().HasDefaultValue(AssetSplitStatus.Draft);
        builder.Property(s => s.Reason).HasMaxLength(500);
        builder.Property(s => s.Notes).HasMaxLength(2000);
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.SourceAsset).WithMany().HasForeignKey(s => s.SourceAssetId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AssetSplitLineConfiguration : IEntityTypeConfiguration<AssetSplitLine>
{
    public void Configure(EntityTypeBuilder<AssetSplitLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.AssetSplitId).IsRequired();
        builder.HasIndex(l => l.AssetSplitId);
        builder.Property(l => l.ResultingAssetId).IsRequired();
        builder.Property(l => l.AllocatedCostPercent).HasColumnType("decimal(5,2)").HasDefaultValue(100m);
        builder.Property(l => l.AllocatedCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.AllocatedAccumulatedDepreciation).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.Notes).HasMaxLength(500);
        builder.HasOne(l => l.AssetSplit).WithMany(s => s.ResultingAssets).HasForeignKey(l => l.AssetSplitId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.ResultingAsset).WithMany().HasForeignKey(l => l.ResultingAssetId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AssetTransferConfiguration : IEntityTypeConfiguration<AssetTransfer>
{
    public void Configure(EntityTypeBuilder<AssetTransfer> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.CompanyId).IsRequired();
        builder.HasIndex(t => t.CompanyId);
        builder.Property(t => t.AssetId).IsRequired();
        builder.HasIndex(t => t.AssetId);
        builder.Property(t => t.TransferNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(t => new { t.CompanyId, t.TransferNumber }).IsUnique();
        builder.Property(t => t.TransferDate).IsRequired();
        builder.Property(t => t.TransferType).HasConversion<int>().IsRequired();
        // Preserve indexes previously created by the external relationship conventions.
        builder.HasIndex(t => t.FromCostCenterId);
        builder.HasIndex(t => t.ToCostCenterId);
        builder.Property(t => t.FromLocation).HasMaxLength(200);
        builder.Property(t => t.ToLocation).HasMaxLength(200);
        builder.Property(t => t.BookValueAtTransfer).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(t => t.AccumulatedDepreciationAtTransfer).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(t => t.Status).HasConversion<int>().HasDefaultValue(AssetTransferStatus.Draft);
        builder.Property(t => t.Reason).HasMaxLength(500);
        builder.Property(t => t.Notes).HasMaxLength(2000);
        builder.HasOne(t => t.Company).WithMany().HasForeignKey(t => t.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.Asset).WithMany().HasForeignKey(t => t.AssetId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CIPAssetConfiguration : IEntityTypeConfiguration<CIPAsset>
{
    public void Configure(EntityTypeBuilder<CIPAsset> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.HasIndex(c => c.CompanyId);
        builder.Property(c => c.SiteId);
        builder.Property(c => c.CIPNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => new { c.CompanyId, c.CIPNumber }).IsUnique();
        builder.Property(c => c.Name).IsRequired().HasMaxLength(200);
        builder.Property(c => c.Description).HasMaxLength(500);
        builder.Property(c => c.StartDate).IsRequired();
        builder.Property(c => c.TotalAccumulatedCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.EstimatedTotalCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.EstimatedUsefulLifeMonths).HasColumnType("decimal(19,4)");
        builder.Property(c => c.CurrencyId).IsRequired();
        builder.Property(c => c.CIPAccountId).IsRequired();
        builder.Property(c => c.Status).HasConversion<int>().HasDefaultValue(CIPAssetStatus.InProgress);
        builder.Property(c => c.Notes).HasMaxLength(2000);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Site).WithMany().HasForeignKey(c => c.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.CIPAccount).WithMany().HasForeignKey(c => c.CIPAccountId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.ResultingAsset).WithMany().HasForeignKey(c => c.ResultingAssetId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CIPCostEntryConfiguration : IEntityTypeConfiguration<CIPCostEntry>
{
    public void Configure(EntityTypeBuilder<CIPCostEntry> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(e => e.CIPAssetId).IsRequired();
        builder.HasIndex(e => e.CIPAssetId);
        builder.Property(e => e.CostDate).IsRequired();
        builder.Property(e => e.Amount).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(e => e.Description).HasMaxLength(500);
        builder.HasOne(e => e.CIPAsset).WithMany(c => c.CostEntries).HasForeignKey(e => e.CIPAssetId).OnDelete(DeleteBehavior.Cascade);
    }
}