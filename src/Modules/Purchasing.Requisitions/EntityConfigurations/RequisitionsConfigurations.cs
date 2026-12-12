using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Purchasing.Requisitions.Entities;

public class PurchaseRequisitionConfiguration : IEntityTypeConfiguration<PurchaseRequisition>
{
    public void Configure(EntityTypeBuilder<PurchaseRequisition> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.Property(r => r.RequisitionNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.RequisitionNumber }).IsUnique();
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(RequisitionStatus.Draft);
        builder.Property(r => r.Justification).HasMaxLength(2000);
        builder.Property(r => r.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Lines).WithOne(l => l.PurchaseRequisition).HasForeignKey(l => l.PurchaseRequisitionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(r => r.Approvals).WithOne(a => a.PurchaseRequisition).HasForeignKey(a => a.PurchaseRequisitionId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class RequisitionLineConfiguration : IEntityTypeConfiguration<RequisitionLine>
{
    public void Configure(EntityTypeBuilder<RequisitionLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.Description).HasMaxLength(500);
        builder.Property(l => l.Quantity).HasColumnType("decimal(15,4)").IsRequired();
        builder.Property(l => l.UnitOfMeasure).HasMaxLength(20);
        builder.Property(l => l.EstimatedUnitPrice).HasColumnType("decimal(19,4)");
        builder.Property(l => l.EstimatedTotal).HasColumnType("decimal(19,4)");
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.PurchaseRequisition).WithMany(r => r.Lines).HasForeignKey(l => l.PurchaseRequisitionId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class RequisitionApprovalConfiguration : IEntityTypeConfiguration<RequisitionApproval>
{
    public void Configure(EntityTypeBuilder<RequisitionApproval> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(a => a.CompanyId).IsRequired();
        builder.Property(a => a.Status).HasConversion<int>().HasDefaultValue(ApprovalStatus.Pending);
        builder.Property(a => a.Comments).HasMaxLength(1000);
        builder.HasOne(a => a.Company).WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.PurchaseRequisition).WithMany(r => r.Approvals).HasForeignKey(a => a.PurchaseRequisitionId).OnDelete(DeleteBehavior.Cascade);
    }
}
