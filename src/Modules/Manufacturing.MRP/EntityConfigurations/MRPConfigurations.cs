using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Manufacturing.MRP.Entities;

namespace OberstoneERP.Modules.Manufacturing.MRP.EntityConfigurations;

public class MRPConfigurationConfiguration : IEntityTypeConfiguration<MRPConfiguration>
{
    public void Configure(EntityTypeBuilder<MRPConfiguration> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(c => c.CompanyId).IsRequired();
        builder.Property(c => c.SiteId);
        builder.Property(c => c.ItemId).IsRequired();
        builder.HasIndex(c => new { c.CompanyId, c.SiteId, c.ItemId }).IsUnique();
        builder.Property(c => c.PlanningMethod).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.SupplySource).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.LotSizingRule).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(c => c.FixedOrderQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(c => c.MinimumOrderQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(c => c.MaximumOrderQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(999999999999.999999m);
        builder.Property(c => c.OrderMultipleQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(1m);
        builder.Property(c => c.PeriodOfSupplyDays).HasDefaultValue(0);
        builder.Property(c => c.ManufacturingLeadTimeDays).HasDefaultValue(0);
        builder.Property(c => c.PurchasingLeadTimeDays).HasDefaultValue(0);
        builder.Property(c => c.SafetyStockQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(c => c.ReorderPointQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(c => c.MaximumStockQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(c => c.MinimumShelfLifeDays).HasDefaultValue(0);
        builder.Property(c => c.PlanningTimeFenceDays).HasDefaultValue(0);
        builder.Property(c => c.PreferredBOMId);
        builder.Property(c => c.PreferredRoutingId);
        builder.Property(c => c.PlannerId);
        builder.Property(c => c.IsMRPPlanned).HasDefaultValue(true);
        builder.Property(c => c.IsActive).HasDefaultValue(true);

        builder.HasOne(c => c.Tenant).WithMany().HasForeignKey(c => c.TenantId);
        builder.HasOne(c => c.Company).WithMany().HasForeignKey(c => c.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Site).WithMany().HasForeignKey(c => c.SiteId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class MRPPlanConfiguration : IEntityTypeConfiguration<MRPPlan>
{
    public void Configure(EntityTypeBuilder<MRPPlan> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(p => p.CompanyId).IsRequired();
        builder.Property(p => p.SiteId);
        builder.Property(p => p.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(p => new { p.CompanyId, p.Code }).IsUnique();
        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Description).HasMaxLength(500);
        builder.Property(p => p.RunType).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(p => p.HorizonStartDate).IsRequired();
        builder.Property(p => p.HorizonEndDate).IsRequired();
        builder.Property(p => p.TimeBucketSize).IsRequired().HasMaxLength(20).HasDefaultValue("Days");
        builder.Property(p => p.StartedAt);
        builder.Property(p => p.CompletedAt);
        builder.Property(p => p.InitiatedBy);
        builder.Property(p => p.IncludeFirmPlannedOrders).HasDefaultValue(true);
        builder.Property(p => p.IncludeSafetyStock).HasDefaultValue(true);
        builder.Property(p => p.GenerateActionMessages).HasDefaultValue(true);
        builder.Property(p => p.IsActive).HasDefaultValue(true);

        builder.HasOne(p => p.Tenant).WithMany().HasForeignKey(p => p.TenantId);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Site).WithMany().HasForeignKey(p => p.SiteId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class MRPPlanDetailConfiguration : IEntityTypeConfiguration<MRPPlanDetail>
{
    public void Configure(EntityTypeBuilder<MRPPlanDetail> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(d => d.MRPPlanId).IsRequired();
        builder.Property(d => d.ItemId).IsRequired();
        builder.Property(d => d.BucketDate).IsRequired();
        builder.HasIndex(d => new { d.MRPPlanId, d.ItemId, d.BucketDate }).IsUnique();
        builder.Property(d => d.GrossRequirements).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(d => d.ScheduledReceipts).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(d => d.ProjectedOnHand).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(d => d.NetRequirements).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(d => d.PlannedOrderReceipt).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(d => d.PlannedOrderReleaseDate).IsRequired();
        builder.Property(d => d.PlannedOrderRelease).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(d => d.LowLevelCode).HasDefaultValue(0);
        builder.Property(d => d.ExceptionFlags).HasMaxLength(200);
        builder.Property(d => d.IsActive).HasDefaultValue(true);

        builder.HasOne(d => d.Tenant).WithMany().HasForeignKey(d => d.TenantId);
        builder.HasOne(d => d.MRPPlan).WithMany(p => p.PlanDetails)
            .HasForeignKey(d => d.MRPPlanId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class PeggingLinkConfiguration : IEntityTypeConfiguration<PeggingLink>
{
    public void Configure(EntityTypeBuilder<PeggingLink> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(p => p.CompanyId).IsRequired();
        builder.Property(p => p.ItemId).IsRequired();
        builder.Property(p => p.MRPPlanId).IsRequired();
        builder.Property(p => p.SupplyType).IsRequired().HasMaxLength(50);
        builder.Property(p => p.SupplyId).IsRequired();
        builder.Property(p => p.SupplyQuantity).HasColumnType("decimal(18,6)");
        builder.Property(p => p.SupplyDate).IsRequired();
        builder.Property(p => p.DemandType).IsRequired().HasMaxLength(50);
        builder.Property(p => p.DemandId).IsRequired();
        builder.Property(p => p.PeggedQuantity).HasColumnType("decimal(18,6)");
        builder.Property(p => p.DemandDate).IsRequired();
        builder.Property(p => p.PeggingLevel).HasDefaultValue(0);
        builder.Property(p => p.IsActive).HasDefaultValue(true);

        builder.HasOne(p => p.Tenant).WithMany().HasForeignKey(p => p.TenantId);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.MRPPlan).WithMany().HasForeignKey(p => p.MRPPlanId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class MRPActionMessageConfiguration : IEntityTypeConfiguration<MRPActionMessage>
{
    public void Configure(EntityTypeBuilder<MRPActionMessage> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(m => m.MRPPlanId).IsRequired();
        builder.Property(m => m.ItemId).IsRequired();
        builder.Property(m => m.ActionType).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(m => m.Priority).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(m => m.Message).IsRequired().HasMaxLength(1000);
        builder.Property(m => m.ReferenceId);
        builder.Property(m => m.ReferenceType).HasMaxLength(50);
        builder.Property(m => m.RecommendedDate);
        builder.Property(m => m.OriginalDate);
        builder.Property(m => m.RecommendedQuantity).HasColumnType("decimal(18,6)");
        builder.Property(m => m.IsAcknowledged).HasDefaultValue(false);
        builder.Property(m => m.AcknowledgedBy);
        builder.Property(m => m.AcknowledgedAt);
        builder.Property(m => m.IsActive).HasDefaultValue(true);

        builder.HasOne(m => m.Tenant).WithMany().HasForeignKey(m => m.TenantId);
        builder.HasOne(m => m.MRPPlan).WithMany(p => p.ActionMessages)
            .HasForeignKey(m => m.MRPPlanId).OnDelete(DeleteBehavior.Cascade);
    }
}
