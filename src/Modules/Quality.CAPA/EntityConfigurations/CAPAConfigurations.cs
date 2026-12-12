using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Quality.CAPA.Entities;

public class CorrectiveActionConfiguration : IEntityTypeConfiguration<CorrectiveAction>
{
    public void Configure(EntityTypeBuilder<CorrectiveAction> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.Property(c => c.CAPANumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => new { c.CompanyId, c.CAPANumber }).IsUnique();
        builder.Property(c => c.Title).IsRequired().HasMaxLength(200);
        builder.Property(c => c.Description).HasMaxLength(3000);
        builder.Property(c => c.RootCause).HasMaxLength(2000);
        builder.Property(c => c.CAPAType).HasConversion<int>().HasDefaultValue(CAPAType.Corrective);
        builder.Property(c => c.Status).HasConversion<int>().HasDefaultValue(CAPAStatus.Open);
        builder.Property(c => c.Priority).HasConversion<int>().HasDefaultValue(CAPAPriority.Medium);
        builder.Property(c => c.VerificationMethod).HasMaxLength(1000);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CAPAInvestigationConfiguration : IEntityTypeConfiguration<CAPAInvestigation>
{
    public void Configure(EntityTypeBuilder<CAPAInvestigation> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(i => i.CompanyId).IsRequired();
        builder.Property(i => i.InvestigationMethod).HasMaxLength(500);
        builder.Property(i => i.Findings).HasMaxLength(3000);
        builder.Property(i => i.RootCauseAnalysis).HasMaxLength(3000);
        builder.HasOne(i => i.Company).WithMany().HasForeignKey(i => i.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.CAPA).WithMany().HasForeignKey(i => i.CAPAId).OnDelete(DeleteBehavior.Cascade);
    }
}
