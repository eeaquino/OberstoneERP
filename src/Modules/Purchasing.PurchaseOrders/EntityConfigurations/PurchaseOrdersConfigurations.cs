using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Purchasing.Common.Entities;
using OberstoneERP.Modules.Purchasing.PurchaseOrders.Entities;

public class PurchaseOrderConfiguration : IEntityTypeConfiguration<PurchaseOrder>
{
    public void Configure(EntityTypeBuilder<PurchaseOrder> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(o => o.CompanyId).IsRequired();
        builder.HasIndex(o => o.CompanyId);
        builder.Property(o => o.VendorId).IsRequired();
        builder.HasIndex(o => o.VendorId);
        builder.Property(o => o.OrderNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(o => new { o.CompanyId, o.OrderNumber }).IsUnique();
        builder.Property(o => o.OrderType).HasConversion<int>().HasDefaultValue(PurchaseOrderType.Standard);
        builder.Property(o => o.Status).HasConversion<int>().HasDefaultValue(PurchaseOrderStatus.Draft);
        builder.HasIndex(o => o.Status);
        builder.Property(o => o.ShipToAddressLine1).HasMaxLength(200);
        builder.Property(o => o.ShipToAddressLine2).HasMaxLength(200);
        builder.Property(o => o.ShipToCity).HasMaxLength(100);
        builder.Property(o => o.ShipToStateProvince).HasMaxLength(100);
        builder.Property(o => o.ShipToPostalCode).HasMaxLength(20);
        builder.Property(o => o.ShipToCountryCode).HasMaxLength(2);
        builder.Property(o => o.BillToAddressLine1).HasMaxLength(200);
        builder.Property(o => o.BillToAddressLine2).HasMaxLength(200);
        builder.Property(o => o.BillToCity).HasMaxLength(100);
        builder.Property(o => o.BillToStateProvince).HasMaxLength(100);
        builder.Property(o => o.BillToPostalCode).HasMaxLength(20);
        builder.Property(o => o.BillToCountryCode).HasMaxLength(2);
        builder.Property(o => o.ExchangeRate).HasColumnType("decimal(19,8)").HasDefaultValue(1m);
        builder.Property(o => o.FreightTerms).HasMaxLength(50);
        builder.Property(o => o.Carrier).HasMaxLength(100);
        builder.Property(o => o.TrackingNumber).HasMaxLength(100);
        builder.Property(o => o.VendorReference).HasMaxLength(100);
        builder.Property(o => o.InternalReference).HasMaxLength(100);
        builder.Property(o => o.Subtotal).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.DiscountAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.FreightAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.MiscellaneousAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.ReceivedAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.InvoicedAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.Notes).HasMaxLength(2000);
        builder.Property(o => o.InternalNotes).HasMaxLength(2000);
        builder.Property(o => o.CancellationReason).HasMaxLength(500);
        builder.HasOne(o => o.Company).WithMany().HasForeignKey(o => o.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(o => o.Vendor).WithMany().HasForeignKey(o => o.VendorId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class PurchaseOrderLineConfiguration : IEntityTypeConfiguration<PurchaseOrderLine>
{
    public void Configure(EntityTypeBuilder<PurchaseOrderLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.PurchaseOrderId).IsRequired();
        builder.HasIndex(l => l.PurchaseOrderId);
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.ItemCode).HasMaxLength(50);
        builder.Property(l => l.VendorItemNumber).HasMaxLength(100);
        builder.Property(l => l.Description).IsRequired().HasMaxLength(500);
        builder.Property(l => l.Quantity).HasColumnType("decimal(19,4)");
        builder.Property(l => l.UnitOfMeasure).HasMaxLength(50);
        builder.Property(l => l.UnitPrice).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.DiscountPercent).HasColumnType("decimal(5,2)").HasDefaultValue(0m);
        builder.Property(l => l.DiscountAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.NetAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.ReceivedQuantity).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.InvoicedQuantity).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.ReturnedQuantity).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.Notes).HasMaxLength(500);
        builder.HasOne(l => l.PurchaseOrder).WithMany(o => o.Lines).HasForeignKey(l => l.PurchaseOrderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class PurchaseReceiptConfiguration : IEntityTypeConfiguration<PurchaseReceipt>
{
    public void Configure(EntityTypeBuilder<PurchaseReceipt> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.PurchaseOrderId).IsRequired();
        builder.HasIndex(r => r.PurchaseOrderId);
        builder.Property(r => r.VendorId).IsRequired();
        builder.Property(r => r.ReceiptNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => new { r.CompanyId, r.ReceiptNumber }).IsUnique();
        builder.Property(r => r.Status).HasConversion<int>().HasDefaultValue(PurchaseReceiptStatus.Draft);
        builder.Property(r => r.PackingSlipNumber).HasMaxLength(100);
        builder.Property(r => r.BillOfLadingNumber).HasMaxLength(100);
        builder.Property(r => r.Carrier).HasMaxLength(100);
        builder.Property(r => r.TrackingNumber).HasMaxLength(100);
        builder.Property(r => r.InspectionStatus).HasMaxLength(50);
        builder.Property(r => r.Notes).HasMaxLength(500);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.PurchaseOrder).WithMany(o => o.Receipts).HasForeignKey(r => r.PurchaseOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.Vendor).WithMany().HasForeignKey(r => r.VendorId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class PurchaseReceiptLineConfiguration : IEntityTypeConfiguration<PurchaseReceiptLine>
{
    public void Configure(EntityTypeBuilder<PurchaseReceiptLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.PurchaseReceiptId).IsRequired();
        builder.HasIndex(l => l.PurchaseReceiptId);
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.ItemCode).HasMaxLength(50);
        builder.Property(l => l.Description).IsRequired().HasMaxLength(500);
        builder.Property(l => l.Quantity).HasColumnType("decimal(19,4)");
        builder.Property(l => l.UnitOfMeasure).HasMaxLength(50);
        builder.Property(l => l.LotNumber).HasMaxLength(100);
        builder.Property(l => l.SerialNumbers).HasMaxLength(2000);
        builder.Property(l => l.InspectionNotes).HasMaxLength(500);
        builder.Property(l => l.Notes).HasMaxLength(500);
        builder.HasOne(l => l.PurchaseReceipt).WithMany(r => r.Lines).HasForeignKey(l => l.PurchaseReceiptId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
