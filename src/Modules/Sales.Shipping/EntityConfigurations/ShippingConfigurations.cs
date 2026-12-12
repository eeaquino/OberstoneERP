using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Sales.Shipping.Entities;

public class SalesDeliveryConfiguration : IEntityTypeConfiguration<SalesDelivery>
{
    public void Configure(EntityTypeBuilder<SalesDelivery> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(d => d.CompanyId).IsRequired();
        builder.Property(d => d.DeliveryNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(d => new { d.CompanyId, d.DeliveryNumber }).IsUnique();
        builder.Property(d => d.TrackingNumber).HasMaxLength(100);
        builder.Property(d => d.Status).HasConversion<int>().HasDefaultValue(DeliveryStatus.Pending);
        builder.Property(d => d.ShipToAddress).HasMaxLength(500);
        builder.Property(d => d.Notes).HasMaxLength(1000);
        builder.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(d => d.Lines).WithOne(l => l.SalesDelivery).HasForeignKey(l => l.SalesDeliveryId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class DeliveryLineConfiguration : IEntityTypeConfiguration<DeliveryLine>
{
    public void Configure(EntityTypeBuilder<DeliveryLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.Quantity).HasColumnType("decimal(15,4)").IsRequired();
        builder.Property(l => l.LotNumber).HasMaxLength(50);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.SalesDelivery).WithMany(d => d.Lines).HasForeignKey(l => l.SalesDeliveryId).OnDelete(DeleteBehavior.Cascade);
    }
}
