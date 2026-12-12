using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Inventory.Receiving.Entities;

public class GoodsReceiptConfiguration : IEntityTypeConfiguration<GoodsReceipt>
{
    public void Configure(EntityTypeBuilder<GoodsReceipt> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.ReceiptNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.ReceiptNumber }).IsUnique();
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(ReceiptStatus.Pending);
        builder.Property(r => r.CarrierName).HasMaxLength(200);
        builder.Property(r => r.TrackingNumber).HasMaxLength(100);
        builder.Property(r => r.Notes).HasMaxLength(1000);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Lines).WithOne(l => l.GoodsReceipt).HasForeignKey(l => l.GoodsReceiptId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class GoodsReceiptLineConfiguration : IEntityTypeConfiguration<GoodsReceiptLine>
{
    public void Configure(EntityTypeBuilder<GoodsReceiptLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.HasIndex(l => l.CompanyId);
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.QuantityReceived).HasColumnType("decimal(15,4)").IsRequired();
        builder.Property(l => l.QuantityOrdered).HasColumnType("decimal(15,4)").IsRequired();
        builder.Property(l => l.LotNumber).HasMaxLength(50);
        builder.Property(l => l.InspectionResult).HasConversion<int>();
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.GoodsReceipt).WithMany(r => r.Lines).HasForeignKey(l => l.GoodsReceiptId).OnDelete(DeleteBehavior.Cascade);
    }
}
