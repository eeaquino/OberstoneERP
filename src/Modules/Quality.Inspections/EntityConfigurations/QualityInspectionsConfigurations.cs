using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Quality.Inspections.Entities;

namespace OberstoneERP.Modules.Quality.Inspections.EntityConfigurations;

public class QualityInspectionConfiguration : IEntityTypeConfiguration<QualityInspection>
{
    public void Configure(EntityTypeBuilder<QualityInspection> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(i => i.CompanyId).IsRequired();
        builder.Property(i => i.SiteId);
        builder.Property(i => i.QualityInspectionPlanId).IsRequired();
        builder.Property(i => i.InspectionNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(i => new { i.CompanyId, i.InspectionNumber }).IsUnique();
        builder.Property(i => i.SourceType).IsRequired().HasConversion<string>().HasMaxLength(30);
        builder.Property(i => i.SourceId);
        builder.Property(i => i.SourceLineId);
        builder.Property(i => i.ItemId);
        builder.Property(i => i.LotSerialId);
        builder.Property(i => i.InspectedQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(i => i.PassedQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(i => i.FailedQuantity).HasColumnType("decimal(18,6)").HasDefaultValue(0m);
        builder.Property(i => i.Status).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(i => i.InspectedBy);
        builder.Property(i => i.InspectedAt);
        builder.Property(i => i.Notes).HasMaxLength(2000);
        builder.HasOne(i => i.Tenant).WithMany().HasForeignKey(i => i.TenantId);
        builder.HasOne(i => i.Company).WithMany().HasForeignKey(i => i.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Site).WithMany().HasForeignKey(i => i.SiteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.QualityInspectionPlan).WithMany()
            .HasForeignKey(i => i.QualityInspectionPlanId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class QualityInspectionResultConfiguration : IEntityTypeConfiguration<QualityInspectionResult>
{
    public void Configure(EntityTypeBuilder<QualityInspectionResult> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.QualityInspectionId).IsRequired();
        builder.Property(r => r.QualityInspectionPlanTestId).IsRequired();
        builder.Property(r => r.QualityTestDefinitionId).IsRequired();
        builder.HasIndex(r => new { r.QualityInspectionId, r.QualityInspectionPlanTestId }).IsUnique();
        builder.Property(r => r.ResultType).IsRequired().HasConversion<string>().HasMaxLength(20);
        builder.Property(r => r.NumericValue).HasColumnType("decimal(18,6)");
        builder.Property(r => r.TextValue).HasMaxLength(2000);
        builder.Property(r => r.SelectedOptionIds).HasMaxLength(1000);
        builder.Property(r => r.IsConforming).HasDefaultValue(true);
        builder.Property(r => r.Notes).HasMaxLength(2000);
        builder.Property(r => r.RecordedBy);
        builder.Property(r => r.RecordedAt);
        builder.HasOne(r => r.Tenant).WithMany().HasForeignKey(r => r.TenantId);
        builder.HasOne(r => r.QualityInspection).WithMany(i => i.Results)
            .HasForeignKey(r => r.QualityInspectionId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(r => r.QualityInspectionPlanTest).WithMany()
            .HasForeignKey(r => r.QualityInspectionPlanTestId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.QualityTestDefinition).WithMany()
            .HasForeignKey(r => r.QualityTestDefinitionId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class QualityInspectionPlanAssignmentConfiguration : IEntityTypeConfiguration<QualityInspectionPlanAssignment>
{
    public void Configure(EntityTypeBuilder<QualityInspectionPlanAssignment> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(a => a.QualityInspectionPlanId).IsRequired();
        builder.Property(a => a.OperationMasterId);
        builder.Property(a => a.RoutingOperationId);
        builder.Property(a => a.WorkOrderOperationId);
        builder.HasIndex(a => new { a.OperationMasterId, a.AssignmentType })
            .IsUnique().HasFilter("\"OperationMasterId\" IS NOT NULL");
        builder.HasIndex(a => new { a.RoutingOperationId, a.AssignmentType })
            .IsUnique().HasFilter("\"RoutingOperationId\" IS NOT NULL");
        builder.HasIndex(a => new { a.WorkOrderOperationId, a.AssignmentType })
            .IsUnique().HasFilter("\"WorkOrderOperationId\" IS NOT NULL");
        builder.Property(a => a.AssignmentType).IsRequired().HasConversion<string>().HasMaxLength(15);
        builder.Property(a => a.IsActive).HasDefaultValue(true);
        builder.HasOne(a => a.Tenant).WithMany().HasForeignKey(a => a.TenantId);
        builder.HasOne(a => a.QualityInspectionPlan).WithMany()
            .HasForeignKey(a => a.QualityInspectionPlanId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.OperationMaster).WithMany()
            .HasForeignKey(a => a.OperationMasterId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(a => a.RoutingOperation).WithMany()
            .HasForeignKey(a => a.RoutingOperationId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(a => a.WorkOrderOperation).WithMany()
            .HasForeignKey(a => a.WorkOrderOperationId).OnDelete(DeleteBehavior.Cascade);
    }
}
