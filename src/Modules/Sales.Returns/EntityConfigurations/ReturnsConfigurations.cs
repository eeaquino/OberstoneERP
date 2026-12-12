using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Sales.Returns.Entities;

public class RMAConfiguration : IEntityTypeConfiguration<RMA>
{
    public void Configure(EntityTypeBuilder<RMA> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.Property(r => r.RMANumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.RMANumber }).IsUnique();
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(RMAStatus.Pending);
        builder.Property(r => r.ReturnReason).HasConversion<int>();
        builder.Property(r => r.CustomerReason).HasMaxLength(2000);
        builder.Property(r => r.InternalNotes).HasMaxLength(2000);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Returns).WithOne(s => s.RMA).HasForeignKey(s => s.RMAId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class SalesReturnConfiguration : IEntityTypeConfiguration<SalesReturn>
{
    public void Configure(EntityTypeBuilder<SalesReturn> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.Property(r => r.ReturnNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.ReturnNumber }).IsUnique();
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(ReturnStatus.Received);
        builder.Property(r => r.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.RMA).WithMany(rma => rma.Returns).HasForeignKey(r => r.RMAId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(r => r.Lines).WithOne(l => l.SalesReturn).HasForeignKey(l => l.SalesReturnId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ReturnLineConfiguration : IEntityTypeConfiguration<ReturnLine>
{
    public void Configure(EntityTypeBuilder<ReturnLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.Quantity).HasColumnType("decimal(15,4)").IsRequired();
        builder.Property(l => l.UnitPrice).HasColumnType("decimal(19,4)").IsRequired();
        builder.Property(l => l.LineTotal).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.Disposition).HasConversion<int>().HasDefaultValue(ReturnDisposition.ReturnToStock);
        builder.Property(l => l.Reason).HasMaxLength(500);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.SalesReturn).WithMany(r => r.Lines).HasForeignKey(l => l.SalesReturnId).OnDelete(DeleteBehavior.Cascade);
    }
}
