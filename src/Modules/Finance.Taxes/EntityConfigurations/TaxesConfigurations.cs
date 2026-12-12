using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Finance.Taxes.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;

public class TaxCodeConfiguration : IEntityTypeConfiguration<TaxCode>
{
    public void Configure(EntityTypeBuilder<TaxCode> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.CompanyId).IsRequired();
        builder.HasIndex(t => t.CompanyId);
        builder.Property(t => t.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(t => new { t.CompanyId, t.Code }).IsUnique();
        builder.Property(t => t.Name).IsRequired().HasMaxLength(200);
        builder.Property(t => t.Description).HasMaxLength(500);
        builder.Property(t => t.TaxType).HasConversion<int>().IsRequired();
        builder.Property(t => t.Category).HasConversion<int>().IsRequired();
        builder.Property(t => t.CountryCode).HasMaxLength(2);
        builder.Property(t => t.StateProvinceCode).HasMaxLength(10);
        builder.Property(t => t.TaxAuthority).HasMaxLength(200);
        builder.Property(t => t.IsRecoverable).HasDefaultValue(true);
        builder.Property(t => t.RecoveryPercent).HasColumnType("decimal(5,2)").HasDefaultValue(100m);
        builder.Property(t => t.CalculationBasis).HasConversion<int>().HasDefaultValue(TaxCalculationBasis.Net);
        builder.Property(t => t.IsCompound).HasDefaultValue(false);
        builder.Property(t => t.IsActive).HasDefaultValue(true);
        builder.Property(t => t.SortOrder).HasDefaultValue(0);
        builder.HasOne(t => t.Company).WithMany().HasForeignKey(t => t.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class TaxRateConfiguration : IEntityTypeConfiguration<TaxRate>
{
    public void Configure(EntityTypeBuilder<TaxRate> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.TaxCodeId).IsRequired();
        builder.HasIndex(r => r.TaxCodeId);
        builder.Property(r => r.EffectiveFrom).IsRequired();
        builder.Property(r => r.Rate).HasColumnType("decimal(7,4)").IsRequired();
        builder.Property(r => r.MinimumAmount).HasColumnType("decimal(19,4)");
        builder.Property(r => r.MaximumAmount).HasColumnType("decimal(19,4)");
        builder.Property(r => r.FixedAmount).HasColumnType("decimal(19,4)");
        builder.Property(r => r.Description).HasMaxLength(500);
        builder.Property(r => r.IsActive).HasDefaultValue(true);
        builder.HasOne(r => r.TaxCode).WithMany(t => t.TaxRates).HasForeignKey(r => r.TaxCodeId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class TaxTransactionConfiguration : IEntityTypeConfiguration<TaxTransaction>
{
    public void Configure(EntityTypeBuilder<TaxTransaction> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.CompanyId).IsRequired();
        builder.HasIndex(t => t.CompanyId);
        builder.Property(t => t.TaxCodeId).IsRequired();
        builder.HasIndex(t => t.TaxCodeId);
        builder.Property(t => t.TaxRateId).IsRequired();
        builder.Property(t => t.SourceDocumentType).HasConversion<int>().IsRequired();
        builder.Property(t => t.SourceDocumentId).IsRequired();
        builder.Property(t => t.SourceDocumentNumber).HasMaxLength(100);
        builder.Property(t => t.TransactionDate).IsRequired();
        builder.Property(t => t.FiscalPeriodId).IsRequired();
        builder.Property(t => t.Direction).HasConversion<int>().IsRequired();
        builder.Property(t => t.TaxableAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(t => t.TaxRatePercent).HasColumnType("decimal(7,4)").HasDefaultValue(0m);
        builder.Property(t => t.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(t => t.RecoverableAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(t => t.NonRecoverableAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(t => t.CurrencyId).IsRequired();
        builder.Property(t => t.ExchangeRate).HasColumnType("decimal(19,8)").HasDefaultValue(1m);
        builder.Property(t => t.FunctionalTaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(t => t.CustomerTaxId).HasMaxLength(50);
        builder.Property(t => t.VendorTaxId).HasMaxLength(50);
        builder.Property(t => t.Status).HasConversion<int>().HasDefaultValue(TaxTransactionStatus.Open);
        builder.Property(t => t.Notes).HasMaxLength(2000);
        builder.HasOne(t => t.Company).WithMany().HasForeignKey(t => t.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.TaxCode).WithMany().HasForeignKey(t => t.TaxCodeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.TaxRate).WithMany().HasForeignKey(t => t.TaxRateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.FiscalPeriod).WithMany().HasForeignKey(t => t.FiscalPeriodId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.Currency).WithMany().HasForeignKey(t => t.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class TaxReturnPeriodConfiguration : IEntityTypeConfiguration<TaxReturnPeriod>
{
    public void Configure(EntityTypeBuilder<TaxReturnPeriod> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.HasIndex(p => p.CompanyId);
        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.PeriodStartDate).IsRequired();
        builder.Property(p => p.PeriodEndDate).IsRequired();
        builder.Property(p => p.DueDate);
        builder.Property(p => p.Status).HasConversion<int>().HasDefaultValue(TaxReturnStatus.Open);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class TaxGroupConfiguration : IEntityTypeConfiguration<TaxGroup>
{
    public void Configure(EntityTypeBuilder<TaxGroup> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(g => g.CompanyId).IsRequired();
        builder.HasIndex(g => g.CompanyId);
        builder.Property(g => g.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(g => new { g.CompanyId, g.Code }).IsUnique();
        builder.Property(g => g.Name).IsRequired().HasMaxLength(200);
        builder.Property(g => g.Description).HasMaxLength(500);
        builder.Property(g => g.IsCompound).HasDefaultValue(false);
        builder.Property(g => g.IsActive).HasDefaultValue(true);
        builder.Property(g => g.SortOrder).HasDefaultValue(0);
        builder.HasOne(g => g.Company).WithMany().HasForeignKey(g => g.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class TaxGroupLineConfiguration : IEntityTypeConfiguration<TaxGroupLine>
{
    public void Configure(EntityTypeBuilder<TaxGroupLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.TaxGroupId).IsRequired();
        builder.HasIndex(l => l.TaxGroupId);
        builder.Property(l => l.TaxCodeId).IsRequired();
        builder.Property(l => l.Sequence).HasDefaultValue(0);
        builder.Property(l => l.IsMandatory).HasDefaultValue(true);
        builder.Property(l => l.Notes).HasMaxLength(500);
        builder.HasOne(l => l.TaxGroup).WithMany(g => g.Lines).HasForeignKey(l => l.TaxGroupId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.TaxCode).WithMany().HasForeignKey(l => l.TaxCodeId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class TaxJurisdictionConfiguration : IEntityTypeConfiguration<TaxJurisdiction>
{
    public void Configure(EntityTypeBuilder<TaxJurisdiction> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(j => j.CompanyId).IsRequired();
        builder.HasIndex(j => j.CompanyId);
        builder.Property(j => j.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(j => new { j.CompanyId, j.Code }).IsUnique();
        builder.Property(j => j.Name).IsRequired().HasMaxLength(200);
        builder.Property(j => j.Level).HasConversion<int>().IsRequired();
        builder.Property(j => j.CountryCode).HasMaxLength(2);
        builder.Property(j => j.StateProvinceCode).HasMaxLength(10);
        builder.Property(j => j.CountyCode).HasMaxLength(20);
        builder.Property(j => j.CityCode).HasMaxLength(20);
        builder.Property(j => j.TaxAuthorityName).HasMaxLength(200);
        builder.Property(j => j.TaxAuthorityContact).HasMaxLength(200);
        builder.Property(j => j.TaxRegistrationNumber).HasMaxLength(50);
        builder.Property(j => j.IsActive).HasDefaultValue(true);
        builder.Property(j => j.Notes).HasMaxLength(2000);
        builder.HasOne(j => j.Company).WithMany().HasForeignKey(j => j.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class TaxRuleConfiguration : IEntityTypeConfiguration<TaxRule>
{
    public void Configure(EntityTypeBuilder<TaxRule> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.Code }).IsUnique();
        builder.Property(r => r.Name).IsRequired().HasMaxLength(200);
        builder.Property(r => r.IsActive).HasDefaultValue(true);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class TaxExemptionCertificateConfiguration : IEntityTypeConfiguration<TaxExemptionCertificate>
{
    public void Configure(EntityTypeBuilder<TaxExemptionCertificate> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.HasIndex(c => c.CompanyId);
        builder.Property(c => c.CertificateNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => new { c.CompanyId, c.CertificateNumber }).IsUnique();
        builder.Property(c => c.IssueDate).IsRequired();
        builder.Property(c => c.Status).HasConversion<int>().HasDefaultValue(TaxExemptionCertificateStatus.Active);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class TaxAuditConfiguration : IEntityTypeConfiguration<TaxAudit>
{
    public void Configure(EntityTypeBuilder<TaxAudit> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(a => a.CompanyId).IsRequired();
        builder.HasIndex(a => a.CompanyId);
        builder.Property(a => a.AuditNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(a => new { a.CompanyId, a.AuditNumber }).IsUnique();
        builder.Property(a => a.StartDate).IsRequired();
        builder.Property(a => a.InitialAssessmentAmount).HasColumnType("decimal(19,4)");
        builder.HasOne(a => a.Company).WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class TaxFilingConfiguration : IEntityTypeConfiguration<TaxFiling>
{
    public void Configure(EntityTypeBuilder<TaxFiling> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(f => f.CompanyId).IsRequired();
        builder.HasIndex(f => f.CompanyId);
        builder.Property(f => f.TaxReturnPeriodId).IsRequired();
        builder.HasIndex(f => f.TaxReturnPeriodId);
        builder.Property(f => f.FilingNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(f => new { f.CompanyId, f.FilingNumber }).IsUnique();
        builder.Property(f => f.FilingDate).IsRequired();
        builder.Property(f => f.TotalTaxableAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(f => f.TotalTaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(f => f.TaxPaidAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Ignore(f => f.BalanceDue);
        builder.Property(f => f.CurrencyId).IsRequired();
        builder.Property(f => f.FilingMethod).HasConversion<int>().HasDefaultValue(TaxFilingMethod.Electronic);
        builder.Property(f => f.ConfirmationNumber).HasMaxLength(50);
        builder.Property(f => f.Status).HasConversion<int>().HasDefaultValue(TaxFilingStatus.Draft);
        builder.Property(f => f.Notes).HasMaxLength(2000);
        builder.HasOne(f => f.Company).WithMany().HasForeignKey(f => f.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(f => f.TaxReturnPeriod).WithMany().HasForeignKey(f => f.TaxReturnPeriodId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(f => f.Currency).WithMany().HasForeignKey(f => f.CurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class TaxReportBoxConfiguration : IEntityTypeConfiguration<TaxReportBox>
{
    public void Configure(EntityTypeBuilder<TaxReportBox> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(b => b.CompanyId).IsRequired();
        builder.HasIndex(b => b.CompanyId);
        builder.Property(b => b.BoxCode).IsRequired().HasMaxLength(20);
        builder.Property(b => b.BoxDescription).HasMaxLength(200);
        builder.HasOne(b => b.Company).WithMany().HasForeignKey(b => b.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}