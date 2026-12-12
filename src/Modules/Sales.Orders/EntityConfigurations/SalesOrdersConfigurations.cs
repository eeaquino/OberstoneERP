using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Sales.Common.Entities;
using OberstoneERP.Modules.Sales.Orders.Entities;

public class SalesOrderConfiguration : IEntityTypeConfiguration<SalesOrder>
{
    public void Configure(EntityTypeBuilder<SalesOrder> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(o => o.CompanyId).IsRequired();
        builder.HasIndex(o => o.CompanyId);
        builder.Property(o => o.CustomerId).IsRequired();
        builder.HasIndex(o => o.CustomerId);
        builder.Property(o => o.OrderNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(o => new { o.CompanyId, o.OrderNumber }).IsUnique();
        builder.Property(o => o.OrderType).HasConversion<int>().HasDefaultValue(SalesOrderType.Standard);
        builder.Property(o => o.Status).HasConversion<int>().HasDefaultValue(SalesOrderStatus.Draft);
        builder.HasIndex(o => o.Status);
        builder.Property(o => o.CustomerPurchaseOrder).HasMaxLength(100);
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
        builder.Property(o => o.Subtotal).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.DiscountAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.FreightAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.MiscellaneousAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.ShippedAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.InvoicedAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(o => o.Notes).HasMaxLength(2000);
        builder.Property(o => o.InternalNotes).HasMaxLength(2000);
        builder.Property(o => o.CancellationReason).HasMaxLength(500);
        builder.Property(o => o.HoldReason).HasMaxLength(500);
        builder.HasOne(o => o.Company).WithMany().HasForeignKey(o => o.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(o => o.Customer).WithMany().HasForeignKey(o => o.CustomerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(o => o.Currency).WithMany().HasForeignKey(o => o.CurrencyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(o => o.PaymentTerms).WithMany().HasForeignKey(o => o.PaymentTermsId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class SalesOrderLineConfiguration : IEntityTypeConfiguration<SalesOrderLine>
{
    public void Configure(EntityTypeBuilder<SalesOrderLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.SalesOrderId).IsRequired();
        builder.HasIndex(l => l.SalesOrderId);
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.ItemCode).HasMaxLength(50);
        builder.Property(l => l.CustomerItemNumber).HasMaxLength(100);
        builder.Property(l => l.Description).IsRequired().HasMaxLength(500);
        builder.Property(l => l.Quantity).HasColumnType("decimal(19,4)");
        builder.Property(l => l.UnitOfMeasure).HasMaxLength(50);
        builder.Property(l => l.UnitPrice).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.DiscountPercent).HasColumnType("decimal(5,2)").HasDefaultValue(0m);
        builder.Property(l => l.DiscountAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.NetAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TaxAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.TotalAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.ShippedQuantity).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.InvoicedQuantity).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.ReturnedQuantity).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.BackorderedQuantity).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(l => l.Notes).HasMaxLength(500);
        builder.HasOne(l => l.SalesOrder).WithMany(o => o.Lines).HasForeignKey(l => l.SalesOrderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.Item).WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class SalesShipmentConfiguration : IEntityTypeConfiguration<SalesShipment>
{
    public void Configure(EntityTypeBuilder<SalesShipment> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.CompanyId).IsRequired();
        builder.HasIndex(s => s.CompanyId);
        builder.Property(s => s.SalesOrderId).IsRequired();
        builder.HasIndex(s => s.SalesOrderId);
        builder.Property(s => s.CustomerId).IsRequired();
        builder.Property(s => s.ShipmentNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(s => new { s.CompanyId, s.ShipmentNumber }).IsUnique();
        builder.Property(s => s.Status).HasConversion<int>().HasDefaultValue(SalesShipmentStatus.Draft);
        builder.Property(s => s.Carrier).HasMaxLength(100);
        builder.Property(s => s.TrackingNumber).HasMaxLength(100);
        builder.Property(s => s.FreightAmount).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(s => s.Weight).HasColumnType("decimal(18,4)");
        builder.Property(s => s.WeightUnitOfMeasure).HasMaxLength(20);
        builder.Property(s => s.Notes).HasMaxLength(500);
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.SalesOrder).WithMany(o => o.Shipments).HasForeignKey(s => s.SalesOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Customer).WithMany().HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class SalesShipmentLineConfiguration : IEntityTypeConfiguration<SalesShipmentLine>
{
    public void Configure(EntityTypeBuilder<SalesShipmentLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.SalesShipmentId).IsRequired();
        builder.HasIndex(l => l.SalesShipmentId);
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.LineNumber).IsRequired();
        builder.Property(l => l.ItemCode).HasMaxLength(50);
        builder.Property(l => l.Description).IsRequired().HasMaxLength(500);
        builder.Property(l => l.Quantity).HasColumnType("decimal(19,4)");
        builder.Property(l => l.UnitOfMeasure).HasMaxLength(50);
        builder.Property(l => l.LotNumber).HasMaxLength(100);
        builder.Property(l => l.SerialNumbers).HasMaxLength(2000);
        builder.Property(l => l.Notes).HasMaxLength(500);
        builder.HasOne(l => l.SalesShipment).WithMany(s => s.Lines).HasForeignKey(l => l.SalesShipmentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}
