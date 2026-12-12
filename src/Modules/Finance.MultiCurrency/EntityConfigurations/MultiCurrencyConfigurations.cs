using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Finance.MultiCurrency.Entities;

public class CurrencyExchangeRateConfiguration : IEntityTypeConfiguration<CurrencyExchangeRate>
{
    public void Configure(EntityTypeBuilder<CurrencyExchangeRate> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.HasIndex(r => new { r.FromCurrencyId, r.ToCurrencyId, r.EffectiveDate, r.RateType }).IsUnique();
        builder.Property(r => r.Rate).HasColumnType("decimal(19,8)").IsRequired();
        builder.Property(r => r.RateType).HasConversion<int>().HasDefaultValue(ExchangeRateType.Spot);
        builder.Property(r => r.Source).HasMaxLength(100);
        builder.Property(r => r.IsActive).HasDefaultValue(true);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.FromCurrency).WithMany().HasForeignKey(r => r.FromCurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.ToCurrency).WithMany().HasForeignKey(r => r.ToCurrencyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CurrencyRevaluationConfiguration : IEntityTypeConfiguration<CurrencyRevaluation>
{
    public void Configure(EntityTypeBuilder<CurrencyRevaluation> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.RevaluationRate).HasColumnType("decimal(19,8)").IsRequired();
        builder.Property(r => r.RevaluationType).HasConversion<int>().HasDefaultValue(RevaluationType.PeriodEnd);
        builder.Property(r => r.TotalGainLoss).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(RevaluationStatus.Draft);
        builder.Property(r => r.Notes).HasMaxLength(1000);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.Currency).WithMany().HasForeignKey(r => r.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Lines).WithOne(l => l.Revaluation).HasForeignKey(l => l.RevaluationId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class RevaluationLineConfiguration : IEntityTypeConfiguration<RevaluationLine>
{
    public void Configure(EntityTypeBuilder<RevaluationLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.HasIndex(l => l.CompanyId);
        builder.Property(l => l.OriginalAmount).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(l => l.RevaluedAmount).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(l => l.GainLoss).HasColumnType("decimal(19,4)").IsRequired();
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.Revaluation).WithMany(r => r.Lines).HasForeignKey(l => l.RevaluationId).OnDelete(DeleteBehavior.Cascade);
    }
}
