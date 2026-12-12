using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Manufacturing.WorkOrders.Entities;

namespace OberstoneERP.Modules.Manufacturing.WorkOrders.EntityConfigurations;

public class WorkOrderConfiguration : IEntityTypeConfiguration<WorkOrder>
{
    public void Configure(EntityTypeBuilder<WorkOrder> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(wo => wo.CompanyId).IsRequired();
        builder.Property(wo => wo.SiteId);
        builder.Property(wo => wo.WorkOrderNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(wo => new { wo.CompanyId, wo.WorkOrderNumber }).IsUnique();
        builder.Property(wo => wo.AssemblyItemId).IsRequired();
        builder.Property(wo => wo.BillOfMaterialId).IsRequired();
        builder.Property(wo => wo.RoutingHeaderId).IsRequired();
        builder.Property(wo => wo.OrderQuantity).HasColumnType("decimal(18,6)");
        builder.Property(wo => wo.OrderUom).IsRequired().HasMaxLength(20).HasDefaultValue("EA");
        builder.Property(wo => wo.CompletedQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(wo => wo.ScrappedQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(wo => wo.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(wo => wo.Priority).HasDefaultValue(2);
        builder.Property(wo => wo.OrderType).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(wo => wo.ReceiptSiteId);
        builder.Property(wo => wo.SourceDemandId);
        builder.Property(wo => wo.SourceDemandType).HasMaxLength(50);
        builder.Property(wo => wo.ScheduledStartDate).IsRequired();
        builder.Property(wo => wo.ScheduledEndDate).IsRequired();
        builder.Property(wo => wo.ActualStartDate);
        builder.Property(wo => wo.ActualEndDate);
        builder.Property(wo => wo.SupervisorId);
        builder.Property(wo => wo.ExternalReference).HasMaxLength(100);
        builder.Property(wo => wo.Notes).HasMaxLength(2000);
        builder.Property(wo => wo.IsActive).HasDefaultValue(true);

        builder.HasOne(wo => wo.Tenant).WithMany().HasForeignKey(wo => wo.TenantId);
        builder.HasOne(wo => wo.Company).WithMany().HasForeignKey(wo => wo.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(wo => wo.Site).WithMany().HasForeignKey(wo => wo.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(wo => wo.ReceiptSite).WithMany().HasForeignKey(wo => wo.ReceiptSiteId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class WorkOrderOperationConfiguration : IEntityTypeConfiguration<WorkOrderOperation>
{
    public void Configure(EntityTypeBuilder<WorkOrderOperation> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(o => o.WorkOrderId).IsRequired();
        builder.Property(o => o.RoutingOperationId).IsRequired();
        builder.Property(o => o.OperationSequence).IsRequired();
        builder.HasIndex(o => new { o.WorkOrderId, o.OperationSequence }).IsUnique();
        builder.Property(o => o.WorkCenterId).IsRequired();
        builder.Property(o => o.Name).IsRequired().HasMaxLength(200);
        builder.Property(o => o.Description).HasMaxLength(500);
        builder.Property(o => o.PlannedSetupHours).HasColumnType("decimal(10,6)").HasDefaultValue(0m);
        builder.Property(o => o.PlannedRunHours).HasColumnType("decimal(10,6)").HasDefaultValue(0m);
        builder.Property(o => o.PlannedTotalHours).HasColumnType("decimal(10,6)").HasDefaultValue(0m);
        builder.Property(o => o.ActualSetupHours).HasColumnType("decimal(10,6)").HasDefaultValue(0m);
        builder.Property(o => o.ActualRunHours).HasColumnType("decimal(10,6)").HasDefaultValue(0m);
        builder.Property(o => o.ScheduledStartDate).IsRequired();
        builder.Property(o => o.ScheduledEndDate).IsRequired();
        builder.Property(o => o.ActualStartDate);
        builder.Property(o => o.ActualEndDate);
        builder.Property(o => o.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(o => o.CompletedQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(o => o.ScrappedQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(o => o.IsActive).HasDefaultValue(true);

        builder.HasOne(o => o.Tenant).WithMany().HasForeignKey(o => o.TenantId);
        builder.HasOne(o => o.WorkOrder).WithMany(wo => wo.WorkOrderOperations)
            .HasForeignKey(o => o.WorkOrderId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(o => o.WorkCenter).WithMany()
            .HasForeignKey(o => o.WorkCenterId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class WorkOrderComponentConfiguration : IEntityTypeConfiguration<WorkOrderComponent>
{
    public void Configure(EntityTypeBuilder<WorkOrderComponent> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(c => c.WorkOrderId).IsRequired();
        builder.Property(c => c.BOMComponentId);
        builder.Property(c => c.ComponentItemId).IsRequired();
        builder.Property(c => c.LineNumber).IsRequired();
        builder.HasIndex(c => new { c.WorkOrderId, c.LineNumber }).IsUnique();
        builder.Property(c => c.RequiredQuantity).HasColumnType("decimal(18,6)");
        builder.Property(c => c.IssuedQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(c => c.RemainingQuantity).HasColumnType("decimal(18,6)");
        builder.Property(c => c.Uom).IsRequired().HasMaxLength(20).HasDefaultValue("EA");
        builder.Property(c => c.RequiredAtOperationSequence);
        builder.Property(c => c.IsBackflush).HasDefaultValue(false);
        builder.Property(c => c.FulfillmentStatus).IsRequired().HasConversion<string>().HasMaxLength(30);

        builder.HasOne(c => c.Tenant).WithMany().HasForeignKey(c => c.TenantId);
        builder.HasOne(c => c.WorkOrder).WithMany(wo => wo.WorkOrderComponents)
            .HasForeignKey(c => c.WorkOrderId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ProductionScheduleConfiguration : IEntityTypeConfiguration<ProductionSchedule>
{
    public void Configure(EntityTypeBuilder<ProductionSchedule> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(ps => ps.CompanyId).IsRequired();
        builder.Property(ps => ps.SiteId);
        builder.Property(ps => ps.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(ps => new { ps.CompanyId, ps.Code }).IsUnique();
        builder.Property(ps => ps.Name).IsRequired().HasMaxLength(200);
        builder.Property(ps => ps.Description).HasMaxLength(500);
        builder.Property(ps => ps.HorizonStartDate).IsRequired();
        builder.Property(ps => ps.HorizonEndDate).IsRequired();
        builder.Property(ps => ps.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(ps => ps.Strategy).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(ps => ps.IsFiniteCapacity).HasDefaultValue(true);
        builder.Property(ps => ps.IsActive).HasDefaultValue(true);

        builder.HasOne(ps => ps.Tenant).WithMany().HasForeignKey(ps => ps.TenantId);
        builder.HasOne(ps => ps.Company).WithMany().HasForeignKey(ps => ps.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(ps => ps.Site).WithMany().HasForeignKey(ps => ps.SiteId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ProductionScheduleEntryConfiguration : IEntityTypeConfiguration<ProductionScheduleEntry>
{
    public void Configure(EntityTypeBuilder<ProductionScheduleEntry> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(e => e.ProductionScheduleId).IsRequired();
        builder.Property(e => e.WorkOrderId).IsRequired();
        builder.Property(e => e.WorkOrderOperationId);
        builder.Property(e => e.ResourceId).IsRequired();
        builder.Property(e => e.PlannedStart).IsRequired();
        builder.Property(e => e.PlannedEnd).IsRequired();
        builder.Property(e => e.ActualStart);
        builder.Property(e => e.ActualEnd);
        builder.Property(e => e.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(e => e.Sequence).HasDefaultValue(0);

        builder.HasOne(e => e.Tenant).WithMany().HasForeignKey(e => e.TenantId);
        builder.HasOne(e => e.ProductionSchedule).WithMany(ps => ps.ScheduleEntries)
            .HasForeignKey(e => e.ProductionScheduleId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(e => e.WorkOrder).WithMany()
            .HasForeignKey(e => e.WorkOrderId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.WorkOrderOperation).WithMany()
            .HasForeignKey(e => e.WorkOrderOperationId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(e => e.Resource).WithMany()
            .HasForeignKey(e => e.ResourceId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CapacityPlanConfiguration : IEntityTypeConfiguration<CapacityPlan>
{
    public void Configure(EntityTypeBuilder<CapacityPlan> builder)
    {
        builder.ConfigureBaseEntity();

        builder.Property(cp => cp.CompanyId).IsRequired();
        builder.Property(cp => cp.SiteId);
        builder.Property(cp => cp.ResourceId).IsRequired();
        builder.Property(cp => cp.TargetType).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(cp => cp.BucketStart).IsRequired();
        builder.Property(cp => cp.BucketEnd).IsRequired();
        builder.HasIndex(cp => new { cp.ResourceId, cp.BucketStart, cp.BucketEnd }).IsUnique();
        builder.Property(cp => cp.AvailableCapacityHours).HasColumnType("decimal(12,4)");
        builder.Property(cp => cp.RequiredCapacityHours).HasColumnType("decimal(12,4)");
        builder.Property(cp => cp.NetCapacityHours).HasColumnType("decimal(12,4)");
        builder.Property(cp => cp.LoadPercentage).HasColumnType("decimal(8,3)");
        builder.Property(cp => cp.IsActive).HasDefaultValue(true);

        builder.HasOne(cp => cp.Tenant).WithMany().HasForeignKey(cp => cp.TenantId);
        builder.HasOne(cp => cp.Company).WithMany().HasForeignKey(cp => cp.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(cp => cp.Site).WithMany().HasForeignKey(cp => cp.SiteId).OnDelete(DeleteBehavior.Restrict);
    }
}
