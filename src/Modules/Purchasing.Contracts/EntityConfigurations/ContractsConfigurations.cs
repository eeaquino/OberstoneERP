using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Purchasing.Contracts.Entities;

public class PurchaseContractConfiguration : IEntityTypeConfiguration<PurchaseContract>
{
    public void Configure(EntityTypeBuilder<PurchaseContract> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.Property(c => c.ContractNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => new { c.CompanyId, c.ContractNumber }).IsUnique();
        builder.Property(c => c.Description).HasMaxLength(2000);
        builder.Property(c => c.ContractValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.ReleasedValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.Status).HasConversion<int>().HasDefaultValue(ContractStatus.Draft);
        builder.Property(c => c.Terms).HasMaxLength(4000);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(c => c.Lines).WithOne(l => l.PurchaseContract).HasForeignKey(l => l.PurchaseContractId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(c => c.Releases).WithOne(r => r.PurchaseContract).HasForeignKey(r => r.PurchaseContractId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ContractLineConfiguration : IEntityTypeConfiguration<ContractLine>
{
    public void Configure(EntityTypeBuilder<ContractLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.Description).HasMaxLength(500);
        builder.Property(l => l.ContractQuantity).HasColumnType("decimal(15,4)").IsRequired();
        builder.Property(l => l.ReleasedQuantity).HasColumnType("decimal(15,4)").HasDefaultValue(0m);
        builder.Property(l => l.UnitPrice).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(l => l.UnitOfMeasure).HasMaxLength(20);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.PurchaseContract).WithMany(c => c.Lines).HasForeignKey(l => l.PurchaseContractId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ContractReleaseConfiguration : IEntityTypeConfiguration<ContractRelease>
{
    public void Configure(EntityTypeBuilder<ContractRelease> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.Property(r => r.ReleaseNumber).IsRequired().HasMaxLength(50);
        builder.Property(r => r.ReleasedValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(ReleaseStatus.Draft);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.PurchaseContract).WithMany(c => c.Releases).HasForeignKey(r => r.PurchaseContractId).OnDelete(DeleteBehavior.Cascade);
    }
}
