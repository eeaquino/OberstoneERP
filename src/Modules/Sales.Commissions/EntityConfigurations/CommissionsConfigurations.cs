using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Sales.Commissions.Entities;

public class CommissionPlanConfiguration : IEntityTypeConfiguration<CommissionPlan>
{
    public void Configure(EntityTypeBuilder<CommissionPlan> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.Property(p => p.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(p => new { p.CompanyId, p.Code }).IsUnique();
        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Basis).HasConversion<int>().HasDefaultValue(CommissionBasis.Revenue);
        builder.Property(p => p.CommissionRate).HasColumnType("decimal(7,4)").IsRequired();
        builder.Property(p => p.MinimumThreshold).HasColumnType("decimal(19,4)");
        builder.Property(p => p.MaximumPayout).HasColumnType("decimal(19,4)");
        builder.Property(p => p.IsActive).HasDefaultValue(true);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CommissionCalculationConfiguration : IEntityTypeConfiguration<CommissionCalculation>
{
    public void Configure(EntityTypeBuilder<CommissionCalculation> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.Property(c => c.BaseAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.CommissionAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.AdjustmentAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.TotalCommission).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.Status).HasConversion<int>().HasDefaultValue(CommissionStatus.Calculated);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.CommissionPlan).WithMany().HasForeignKey(c => c.CommissionPlanId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CommissionPaymentConfiguration : IEntityTypeConfiguration<CommissionPayment>
{
    public void Configure(EntityTypeBuilder<CommissionPayment> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.Property(p => p.Amount).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(p => p.Reference).HasMaxLength(100);
        builder.Property(p => p.PaymentMethod).HasConversion<int>().HasDefaultValue(PaymentMethod.BankTransfer);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
