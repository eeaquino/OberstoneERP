using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.HR.Payroll.Entities;

public class SalaryStructureConfiguration : IEntityTypeConfiguration<SalaryStructure>
{
    public void Configure(EntityTypeBuilder<SalaryStructure> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.CompanyId).IsRequired();
        builder.HasIndex(s => s.CompanyId);
        builder.Property(s => s.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(s => new { s.CompanyId, s.Code }).IsUnique();
        builder.Property(s => s.Name).IsRequired().HasMaxLength(200);
        builder.Property(s => s.BasicSalary).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(s => s.HousingAllowance).HasColumnType("decimal(19,4)");
        builder.Property(s => s.TransportAllowance).HasColumnType("decimal(19,4)");
        builder.Property(s => s.OtherAllowances).HasColumnType("decimal(19,4)");
        builder.Property(s => s.TotalEarnings).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.IsActive).HasDefaultValue(true);
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class PayrollRunConfiguration : IEntityTypeConfiguration<PayrollRun>
{
    public void Configure(EntityTypeBuilder<PayrollRun> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.RunNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.RunNumber }).IsUnique();
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(PayrollRunStatus.Draft);
        builder.Property(r => r.TotalGross).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.TotalDeductions).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.TotalNetPay).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.TotalEmployerCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Lines).WithOne(l => l.PayrollRun).HasForeignKey(l => l.PayrollRunId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(r => r.PaySlips).WithOne(p => p.PayrollRun).HasForeignKey(p => p.PayrollRunId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class PayrollLineConfiguration : IEntityTypeConfiguration<PayrollLine>
{
    public void Configure(EntityTypeBuilder<PayrollLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.HasIndex(l => l.CompanyId);
        builder.Property(l => l.BasicPay).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.Allowances).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.OvertimePay).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.Bonus).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.GrossPay).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TaxDeduction).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.SocialSecurity).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.OtherDeductions).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TotalDeductions).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.NetPay).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.EmployerContribution).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.PayrollRun).WithMany(r => r.Lines).HasForeignKey(l => l.PayrollRunId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class PaySlipConfiguration : IEntityTypeConfiguration<PaySlip>
{
    public void Configure(EntityTypeBuilder<PaySlip> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.HasIndex(p => p.CompanyId);
        builder.Property(p => p.SlipNumber).IsRequired().HasMaxLength(50);
        builder.Property(p => p.GrossPay).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(p => p.NetPay).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(p => p.PdfStoragePath).HasMaxLength(500);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.PayrollRun).WithMany(r => r.PaySlips).HasForeignKey(p => p.PayrollRunId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class DeductionConfiguration : IEntityTypeConfiguration<Deduction>
{
    public void Configure(EntityTypeBuilder<Deduction> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(d => d.CompanyId).IsRequired();
        builder.HasIndex(d => d.CompanyId);
        builder.Property(d => d.Code).IsRequired().HasMaxLength(50);
        builder.Property(d => d.Name).IsRequired().HasMaxLength(200);
        builder.Property(d => d.DeductionType).HasConversion<int>();
        builder.Property(d => d.Amount).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(d => d.Percentage).HasColumnType("decimal(7,4)");
        builder.Property(d => d.IsRecurring).HasDefaultValue(true);
        builder.Property(d => d.IsActive).HasDefaultValue(true);
        builder.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
