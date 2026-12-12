using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Inventory.PhysicalCount.Entities;

public class PhysicalCountConfiguration : IEntityTypeConfiguration<PhysicalCount>
{
    public void Configure(EntityTypeBuilder<PhysicalCount> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.Property(c => c.CountNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => new { c.CompanyId, c.CountNumber }).IsUnique();
        builder.Property(c => c.Status).HasConversion<int>().HasDefaultValue(CountStatus.Draft);
        builder.Property(c => c.TotalVarianceValue).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(c => c.Notes).HasMaxLength(1000);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(c => c.Lines).WithOne(l => l.PhysicalCount).HasForeignKey(l => l.PhysicalCountId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class PhysicalCountLineConfiguration : IEntityTypeConfiguration<PhysicalCountLine>
{
    public void Configure(EntityTypeBuilder<PhysicalCountLine> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.Property(l => l.LotNumber).HasMaxLength(50);
        builder.Property(l => l.SystemQuantity).HasColumnType("decimal(15,4)").IsRequired();
        builder.Property(l => l.CountedQuantity).HasColumnType("decimal(15,4)");
        builder.Property(l => l.Variance).HasColumnType("decimal(15,4)");
        builder.Property(l => l.CounterName).HasMaxLength(200);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.PhysicalCount).WithMany(c => c.Lines).HasForeignKey(l => l.PhysicalCountId).OnDelete(DeleteBehavior.Cascade);
    }
}
