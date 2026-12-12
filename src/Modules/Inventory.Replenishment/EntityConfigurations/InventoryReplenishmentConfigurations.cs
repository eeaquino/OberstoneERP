using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Inventory.Replenishment.Entities;

/// <summary>
/// Entity type configurations for Inventory.Replenishment module.
/// </summary>
public class ReplenishmentRuleConfiguration : IEntityTypeConfiguration<ReplenishmentRule>
{
    public void Configure(EntityTypeBuilder<ReplenishmentRule> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.HasIndex(r => r.CompanyId);
        builder.Property(r => r.ItemId).IsRequired();
        builder.HasIndex(r => r.ItemId);
        builder.Property(r => r.WarehouseId).IsRequired();
        builder.HasIndex(r => new { r.ItemId, r.WarehouseId }).IsUnique();
        builder.Property(r => r.Strategy).HasConversion<int>().HasDefaultValue(ReplenishmentStrategy.MinMax);
        builder.Property(r => r.Source).HasConversion<int>().HasDefaultValue(ReplenishmentSource.Purchase);
        builder.Property(r => r.SourceWarehouseId);
        builder.Property(r => r.MinQuantity).HasColumnType("decimal(18,4)");
        builder.Property(r => r.MaxQuantity).HasColumnType("decimal(18,4)");
        builder.Property(r => r.ReorderPoint).HasColumnType("decimal(18,4)");
        builder.Property(r => r.ReorderQuantity).HasColumnType("decimal(18,4)");
        builder.Property(r => r.SafetyStockQuantity).HasColumnType("decimal(18,4)");
        builder.Property(r => r.EconomicOrderQuantity).HasColumnType("decimal(18,4)");
        builder.Property(r => r.DaysOfSupply).HasColumnType("decimal(8,2)");
        builder.Property(r => r.RoundingMultiple).HasColumnType("decimal(18,4)");
        builder.Property(r => r.MinimumOrderQuantity).HasColumnType("decimal(18,4)");
        builder.Property(r => r.MaximumOrderQuantity).HasColumnType("decimal(18,4)");
        builder.Property(r => r.KanbanCardQuantity).HasColumnType("decimal(18,4)");
        builder.Property(r => r.IsActive).HasDefaultValue(true);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.Item).WithMany().HasForeignKey(r => r.ItemId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class KanbanCardConfiguration : IEntityTypeConfiguration<KanbanCard>
{
    public void Configure(EntityTypeBuilder<KanbanCard> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(c => c.CompanyId).IsRequired();
        builder.HasIndex(c => c.CompanyId);
        builder.Property(c => c.ReplenishmentRuleId).IsRequired();
        builder.HasIndex(c => c.ReplenishmentRuleId);
        builder.Property(c => c.ItemId).IsRequired();
        builder.Property(c => c.CardNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(c => new { c.CompanyId, c.CardNumber }).IsUnique();
        builder.Property(c => c.Status).HasConversion<int>().HasDefaultValue(KanbanCardStatus.Empty);
        builder.Property(c => c.Quantity).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(c => c.StatusChangedAt).IsRequired();
        builder.Property(c => c.ReplenishmentReference).HasMaxLength(100);
        builder.Property(c => c.IsActive).HasDefaultValue(true);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.ReplenishmentRule).WithMany().HasForeignKey(c => c.ReplenishmentRuleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Item).WithMany().HasForeignKey(c => c.ItemId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class KanbanBoardConfiguration : IEntityTypeConfiguration<KanbanBoard>
{
    public void Configure(EntityTypeBuilder<KanbanBoard> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(b => b.CompanyId).IsRequired();
        builder.HasIndex(b => b.CompanyId);
        builder.Property(b => b.WarehouseId).IsRequired();
        builder.HasIndex(b => b.WarehouseId);
        builder.Property(b => b.Name).IsRequired().HasMaxLength(200);
        builder.Property(b => b.Description).HasMaxLength(500);
        builder.Property(b => b.SystemType).HasConversion<int>().HasDefaultValue(KanbanSystemType.TwoBin);
        builder.Property(b => b.IsActive).HasDefaultValue(true);
        builder.HasOne(b => b.Company).WithMany().HasForeignKey(b => b.CompanyId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ReplenishmentEventConfiguration : IEntityTypeConfiguration<ReplenishmentEvent>
{
    public void Configure(EntityTypeBuilder<ReplenishmentEvent> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(e => e.CompanyId).IsRequired();
        builder.HasIndex(e => e.CompanyId);
        builder.Property(e => e.ReplenishmentRuleId).IsRequired();
        builder.HasIndex(e => e.ReplenishmentRuleId);
        builder.Property(e => e.ItemId).IsRequired();
        builder.HasIndex(e => e.ItemId);
        builder.Property(e => e.WarehouseId).IsRequired();
        builder.Property(e => e.EventNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(e => new { e.CompanyId, e.EventNumber }).IsUnique();
        builder.Property(e => e.Status).HasConversion<int>().HasDefaultValue(ReplenishmentEventStatus.Generated);
        builder.Property(e => e.Trigger).HasConversion<int>().IsRequired();
        builder.Property(e => e.Quantity).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(e => e.GeneratedAt).IsRequired();
        builder.Property(e => e.SourceDocumentType).HasMaxLength(50);
        builder.Property(e => e.SourceDocumentNumber).HasMaxLength(50);
        builder.Property(e => e.TriggerStockLevel).HasColumnType("decimal(18,4)");
        builder.Property(e => e.CurrentStockLevel).HasColumnType("decimal(18,4)");
        builder.Property(e => e.Notes).HasMaxLength(500);
        builder.HasOne(e => e.Company).WithMany().HasForeignKey(e => e.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.ReplenishmentRule).WithMany().HasForeignKey(e => e.ReplenishmentRuleId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.Item).WithMany().HasForeignKey(e => e.ItemId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.KanbanCard).WithMany().HasForeignKey(e => e.KanbanCardId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class DemandHistoryConfiguration : IEntityTypeConfiguration<DemandHistory>
{
    public void Configure(EntityTypeBuilder<DemandHistory> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(d => d.CompanyId).IsRequired();
        builder.HasIndex(d => d.CompanyId);
        builder.Property(d => d.ItemId).IsRequired();
        builder.HasIndex(d => d.ItemId);
        builder.Property(d => d.WarehouseId).IsRequired();
        builder.Property(d => d.PeriodStart).IsRequired();
        builder.Property(d => d.PeriodEnd).IsRequired();
        builder.Property(d => d.PeriodType).HasConversion<int>().HasDefaultValue(DemandPeriodType.Daily);
        builder.Property(d => d.DemandQuantity).HasColumnType("decimal(18,4)").IsRequired();
        builder.Property(d => d.Category).HasConversion<int>().HasDefaultValue(DemandCategory.Actual);
        builder.HasIndex(d => new { d.ItemId, d.WarehouseId, d.PeriodStart, d.PeriodType }).IsUnique();
        builder.HasOne(d => d.Company).WithMany().HasForeignKey(d => d.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(d => d.Item).WithMany().HasForeignKey(d => d.ItemId).OnDelete(DeleteBehavior.Restrict);
    }
}
