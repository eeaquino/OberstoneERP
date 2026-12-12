using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Finance.FinancialReporting.Entities;

public class ReportTemplateConfiguration : IEntityTypeConfiguration<ReportTemplate>
{
    public void Configure(EntityTypeBuilder<ReportTemplate> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.CompanyId).IsRequired();
        builder.HasIndex(t => t.CompanyId);
        builder.Property(t => t.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(t => new { t.CompanyId, t.Code }).IsUnique();
        builder.Property(t => t.Name).IsRequired().HasMaxLength(200);
        builder.Property(t => t.ReportType).HasConversion<int>();
        builder.Property(t => t.HeaderSection).HasMaxLength(4000);
        builder.Property(t => t.FooterSection).HasMaxLength(4000);
        builder.Property(t => t.IsActive).HasDefaultValue(true);
        builder.HasOne(t => t.Company).WithMany().HasForeignKey(t => t.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class FinancialReportConfiguration : IEntityTypeConfiguration<FinancialReport>
{
    public void Configure(EntityTypeBuilder<FinancialReport> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.Code }).IsUnique();
        builder.Property(r => r.Name).IsRequired().HasMaxLength(200);
        builder.Property(r => r.ReportType).HasConversion<int>();
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(ReportStatus.Draft);
        builder.Property(r => r.Notes).HasMaxLength(2000);
        builder.Property(r => r.TotalAssets).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.TotalLiabilities).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.TotalEquity).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.NetIncome).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.ReportTemplate).WithMany(t => t.Reports).HasForeignKey(r => r.ReportTemplateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Lines).WithOne(l => l.FinancialReport).HasForeignKey(l => l.FinancialReportId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ReportLineConfiguration : IEntityTypeConfiguration<ReportLine>
{
    public void Configure(EntityTypeBuilder<ReportLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.HasIndex(l => l.CompanyId);
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.AccountRangeFrom).HasMaxLength(50);
        builder.Property(l => l.AccountRangeTo).HasMaxLength(50);
        builder.Property(l => l.Description).IsRequired().HasMaxLength(200);
        builder.Property(l => l.Amount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.ComparativeAmount).HasColumnType("decimal(19,4)");
        builder.Property(l => l.LineType).HasConversion<int>().HasDefaultValue(ReportLineType.Detail);
        builder.Property(l => l.Formula).HasMaxLength(500);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.FinancialReport).WithMany(r => r.Lines).HasForeignKey(l => l.FinancialReportId).OnDelete(DeleteBehavior.Cascade);
    }
}
