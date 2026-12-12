using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Inventory.LotSerial.Entities;

/// <summary>
/// Entity type configurations for Inventory.LotSerial module.
/// </summary>
public class LotNumberConfiguration : IEntityTypeConfiguration<LotNumber>
{
    public void Configure(EntityTypeBuilder<LotNumber> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(l => l.CompanyId).IsRequired();
        builder.HasIndex(l => l.CompanyId);
        builder.Property(l => l.ItemId).IsRequired();
        builder.HasIndex(l => l.ItemId);
        builder.Property(l => l.LotCode).IsRequired().HasMaxLength(100);
        builder.HasIndex(l => new { l.CompanyId, l.ItemId, l.LotCode }).IsUnique();
        builder.Property(l => l.Description).HasMaxLength(500);
        builder.Property(l => l.ReceiptReference).HasMaxLength(100);
        builder.Property(l => l.SupplierLotNumber).HasMaxLength(100);
        builder.Property(l => l.CertificationNumber).HasMaxLength(100);
        builder.Property(l => l.CountryOfOrigin).HasMaxLength(2);
        builder.Property(l => l.Status).HasConversion<int>().HasDefaultValue(LotStatus.Available);
        builder.Property(l => l.OriginalQuantity).HasColumnType("decimal(18,4)").HasDefaultValue(0m);
        builder.Property(l => l.RemainingQuantity).HasColumnType("decimal(18,4)").HasDefaultValue(0m);
        builder.Property(l => l.HoldReason).HasMaxLength(500);
        builder.Property(l => l.Attribute1).HasMaxLength(200);
        builder.Property(l => l.Attribute2).HasMaxLength(200);
        builder.Property(l => l.Attribute3).HasMaxLength(200);
        builder.Property(l => l.Attribute4).HasMaxLength(200);
        builder.Property(l => l.Attribute5).HasMaxLength(200);
        builder.Property(l => l.AttributeNumeric1).HasColumnType("decimal(18,4)");
        builder.Property(l => l.AttributeNumeric2).HasColumnType("decimal(18,4)");
        builder.Property(l => l.LotNumberTemplateId);
        builder.Property(l => l.ItemLotTemplateId);
        builder.HasOne(l => l.Company).WithMany().HasForeignKey(l => l.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.Item).WithMany().HasForeignKey(l => l.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.LotNumberTemplate).WithMany().HasForeignKey(l => l.LotNumberTemplateId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(l => l.ItemLotTemplate).WithMany().HasForeignKey(l => l.ItemLotTemplateId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class SerialNumberConfiguration : IEntityTypeConfiguration<SerialNumber>
{
    public void Configure(EntityTypeBuilder<SerialNumber> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.CompanyId).IsRequired();
        builder.HasIndex(s => s.CompanyId);
        builder.Property(s => s.ItemId).IsRequired();
        builder.HasIndex(s => s.ItemId);
        builder.Property(s => s.SerialCode).IsRequired().HasMaxLength(100);
        builder.HasIndex(s => new { s.CompanyId, s.ItemId, s.SerialCode }).IsUnique();
        builder.Property(s => s.Description).HasMaxLength(500);
        builder.Property(s => s.Status).HasConversion<int>().HasDefaultValue(SerialStatus.Available);
        builder.Property(s => s.CurrentWarehouseId);
        builder.Property(s => s.CurrentBinId);
        builder.Property(s => s.LotId);
        builder.Property(s => s.ReceiptReference).HasMaxLength(100);
        builder.Property(s => s.ShipmentReference).HasMaxLength(100);
        builder.Property(s => s.SupplierSerialNumber).HasMaxLength(100);
        builder.Property(s => s.HoldReason).HasMaxLength(500);
        builder.Property(s => s.ParentSerialId);
        builder.Property(s => s.Attribute1).HasMaxLength(200);
        builder.Property(s => s.Attribute2).HasMaxLength(200);
        builder.Property(s => s.Attribute3).HasMaxLength(200);
        builder.Property(s => s.Attribute4).HasMaxLength(200);
        builder.Property(s => s.Attribute5).HasMaxLength(200);
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Item).WithMany().HasForeignKey(s => s.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Lot).WithMany().HasForeignKey(s => s.LotId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(s => s.ParentSerial).WithMany(s => s.ChildSerials).HasForeignKey(s => s.ParentSerialId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class LotNumberTemplateConfiguration : IEntityTypeConfiguration<LotNumberTemplate>
{
    public void Configure(EntityTypeBuilder<LotNumberTemplate> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.CompanyId).IsRequired();
        builder.HasIndex(t => t.CompanyId);
        builder.Property(t => t.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(t => new { t.CompanyId, t.Code }).IsUnique();
        builder.Property(t => t.Name).IsRequired().HasMaxLength(200);
        builder.Property(t => t.Description).HasMaxLength(500);
        builder.Property(t => t.FormatPattern).IsRequired().HasMaxLength(200);
        builder.Property(t => t.NextSequenceNumber).HasDefaultValue(1L);
        builder.Property(t => t.SequenceLength).HasDefaultValue(4);
        builder.Property(t => t.Prefix).HasMaxLength(20);
        builder.Property(t => t.Suffix).HasMaxLength(20);
        builder.Property(t => t.Scope).HasConversion<int>().HasDefaultValue(LotTemplateScope.Company);
        builder.Property(t => t.IsContinuous).HasDefaultValue(true);
        builder.Property(t => t.Notes).HasMaxLength(500);
        builder.Property(t => t.IsActive).HasDefaultValue(true);
        builder.Property(t => t.SequenceSource).HasConversion<int>().HasDefaultValue(LotSequenceSource.Template);
        builder.Property(t => t.GlobalLotSequenceId);
        builder.HasOne(t => t.Company).WithMany().HasForeignKey(t => t.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.GlobalLotSequence).WithMany(g => g.Templates).HasForeignKey(t => t.GlobalLotSequenceId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class ItemLotTemplateConfiguration : IEntityTypeConfiguration<ItemLotTemplate>
{
    public void Configure(EntityTypeBuilder<ItemLotTemplate> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(i => i.CompanyId).IsRequired();
        builder.HasIndex(i => i.CompanyId);
        builder.Property(i => i.ItemId).IsRequired();
        builder.HasIndex(i => i.ItemId);
        builder.Property(i => i.LotNumberTemplateId).IsRequired();
        builder.HasIndex(i => i.LotNumberTemplateId);
        builder.HasIndex(i => new { i.ItemId, i.LotNumberTemplateId }).IsUnique();
        builder.Property(i => i.OverridePrefix).HasMaxLength(20);
        builder.Property(i => i.OverrideSuffix).HasMaxLength(20);
        builder.Property(i => i.OverrideFormatPattern).HasMaxLength(200);
        builder.Property(i => i.CurrentSequence).HasDefaultValue(1L);
        builder.Property(i => i.SequenceSource).HasConversion<int>().HasDefaultValue(LotSequenceSource.Template);
        builder.Property(i => i.GlobalLotSequenceId);
        builder.Property(i => i.IsActive).HasDefaultValue(true);
        builder.HasOne(i => i.Company).WithMany().HasForeignKey(i => i.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Item).WithMany().HasForeignKey(i => i.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.LotNumberTemplate).WithMany(t => t.ItemLotTemplates).HasForeignKey(i => i.LotNumberTemplateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.GlobalLotSequence).WithMany(g => g.ItemLotTemplates).HasForeignKey(i => i.GlobalLotSequenceId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class GlobalLotSequenceConfiguration : IEntityTypeConfiguration<GlobalLotSequence>
{
    public void Configure(EntityTypeBuilder<GlobalLotSequence> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(g => g.CompanyId).IsRequired();
        builder.HasIndex(g => g.CompanyId);
        builder.Property(g => g.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(g => new { g.CompanyId, g.Code }).IsUnique();
        builder.Property(g => g.Name).IsRequired().HasMaxLength(200);
        builder.Property(g => g.Description).HasMaxLength(500);
        builder.Property(g => g.NextSequenceNumber).HasDefaultValue(1L);
        builder.Property(g => g.SequenceLength).HasDefaultValue(6);
        builder.Property(g => g.IsContinuous).HasDefaultValue(true);
        builder.Property(g => g.Notes).HasMaxLength(500);
        builder.Property(g => g.IsActive).HasDefaultValue(true);
        builder.HasOne(g => g.Company).WithMany().HasForeignKey(g => g.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class LotTransactionConfiguration : IEntityTypeConfiguration<LotTransaction>
{
    public void Configure(EntityTypeBuilder<LotTransaction> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.CompanyId).IsRequired();
        builder.HasIndex(t => t.CompanyId);
        builder.Property(t => t.TransactionNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(t => new { t.CompanyId, t.TransactionNumber }).IsUnique();
        builder.Property(t => t.TransactionDate).IsRequired();
        builder.Property(t => t.TransactionType).HasConversion<int>().HasDefaultValue(LotTransactionType.ProductionConsumption);
        builder.Property(t => t.SourceLotId).IsRequired();
        builder.HasIndex(t => t.SourceLotId);
        builder.Property(t => t.SourceItemId).IsRequired();
        builder.Property(t => t.SourceQuantity).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(t => t.SourceUomId).IsRequired();
        builder.Property(t => t.SourceQuantityBase).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(t => t.DestinationLotId).IsRequired();
        builder.HasIndex(t => t.DestinationLotId);
        builder.Property(t => t.DestinationItemId).IsRequired();
        builder.Property(t => t.DestinationQuantity).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(t => t.DestinationUomId).IsRequired();
        builder.Property(t => t.DestinationQuantityBase).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(t => t.ProductionOrderNumber).HasMaxLength(50);
        builder.Property(t => t.WorkCenterCode).HasMaxLength(20);
        builder.Property(t => t.BomRevision).HasMaxLength(20);
        builder.Property(t => t.Reference).HasMaxLength(100);
        builder.Property(t => t.Notes).HasMaxLength(500);
        builder.HasOne(t => t.Company).WithMany().HasForeignKey(t => t.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.SourceLot).WithMany(l => l.SourceTransactions).HasForeignKey(t => t.SourceLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.DestinationLot).WithMany(l => l.DestinationTransactions).HasForeignKey(t => t.DestinationLotId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class LotTraceConfiguration : IEntityTypeConfiguration<LotTrace>
{
    public void Configure(EntityTypeBuilder<LotTrace> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.CompanyId).IsRequired();
        builder.HasIndex(t => t.CompanyId);
        builder.Property(t => t.AncestorLotId).IsRequired();
        builder.HasIndex(t => t.AncestorLotId);
        builder.Property(t => t.DescendantLotId).IsRequired();
        builder.HasIndex(t => t.DescendantLotId);
        // Primary lookup: find all traces for a given ancestor, or all traces for a given descendant
        builder.HasIndex(t => new { t.AncestorLotId, t.Depth });
        builder.HasIndex(t => new { t.DescendantLotId, t.Depth });
        // Unique constraint: no duplicate ancestor→descendant pairs
        builder.HasIndex(t => new { t.AncestorLotId, t.DescendantLotId }).IsUnique();
        builder.Property(t => t.Depth).IsRequired();
        builder.Property(t => t.AncestorQuantity).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(t => t.DescendantQuantity).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(t => t.TracePath).HasMaxLength(2000);
        builder.Property(t => t.FirstTransactionId);
        builder.Property(t => t.LastTransactionId);
        builder.HasOne(t => t.Company).WithMany().HasForeignKey(t => t.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.AncestorLot).WithMany(l => l.DescendantTraces).HasForeignKey(t => t.AncestorLotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.DescendantLot).WithMany(l => l.AncestorTraces).HasForeignKey(t => t.DescendantLotId).OnDelete(DeleteBehavior.Restrict);
    }
}
