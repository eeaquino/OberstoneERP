using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Purchasing.Receiving.Entities;

public class PurchaseReceiptConfiguration : IEntityTypeConfiguration<PurchaseReceipt>
{
    public void Configure(EntityTypeBuilder<PurchaseReceipt> builder)
    {
        builder.ConfigureBaseEntity();
        builder.ToTable("PurchasingReceivingReceipts");
        builder.Property(r => r.CompanyId).IsRequired();
        builder.Property(r => r.ReceiptNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.ReceiptNumber }).IsUnique();
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(ReceiptStatus.Received);
        builder.Property(r => r.PackingSlipNumber).HasMaxLength(50);
        builder.Property(r => r.BillOfLading).HasMaxLength(50);
        builder.Property(r => r.Notes).HasMaxLength(1000);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(r => r.Lines).WithOne(l => l.PurchaseReceipt).HasForeignKey(l => l.PurchaseReceiptId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class PurchaseReceiptLineConfiguration : IEntityTypeConfiguration<PurchaseReceiptLine>
{
    public void Configure(EntityTypeBuilder<PurchaseReceiptLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.ToTable("PurchasingReceivingReceiptLines");
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.QuantityReceived).HasColumnType("decimal(15,4)").IsRequired();
        builder.Property(l => l.QuantityAccepted).HasColumnType("decimal(15,4)").HasDefaultValue(0m);
        builder.Property(l => l.QuantityRejected).HasColumnType("decimal(15,4)").HasDefaultValue(0m);
        builder.Property(l => l.RejectionReason).HasMaxLength(500);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.PurchaseReceipt).WithMany(r => r.Lines).HasForeignKey(l => l.PurchaseReceiptId).OnDelete(DeleteBehavior.Cascade);
    }
}
