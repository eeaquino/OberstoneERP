using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Platform.Workflow.Entities;

public class WorkflowDefinitionConfiguration : IEntityTypeConfiguration<WorkflowDefinition>
{
    public void Configure(EntityTypeBuilder<WorkflowDefinition> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(w => w.CompanyId).IsRequired();
        builder.Property(w => w.Code).IsRequired().HasMaxLength(50);
        builder.HasIndex(w => new { w.CompanyId, w.Code }).IsUnique();
        builder.Property(w => w.Name).IsRequired().HasMaxLength(200);
        builder.Property(w => w.EntityType).HasMaxLength(100);
        builder.Property(w => w.Description).HasMaxLength(1000);
        builder.Property(w => w.IsActive).HasDefaultValue(true);
        builder.Property(w => w.Trigger).HasConversion<int>().HasDefaultValue(WorkflowTrigger.OnSubmit);
        builder.HasOne(w => w.Company).WithMany().HasForeignKey(w => w.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(w => w.Steps).WithOne(s => s.WorkflowDefinition).HasForeignKey(s => s.WorkflowDefinitionId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class WorkflowStepConfiguration : IEntityTypeConfiguration<WorkflowStep>
{
    public void Configure(EntityTypeBuilder<WorkflowStep> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(s => s.CompanyId).IsRequired();
        builder.Property(s => s.Name).IsRequired().HasMaxLength(200);
        builder.Property(s => s.StepType).HasConversion<int>().HasDefaultValue(WorkflowStepType.AnyApprover);
        builder.Property(s => s.AmountThreshold).HasPrecision(18, 4);
        builder.HasOne(s => s.Company).WithMany().HasForeignKey(s => s.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.WorkflowDefinition).WithMany(w => w.Steps).HasForeignKey(s => s.WorkflowDefinitionId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class WorkflowInstanceConfiguration : IEntityTypeConfiguration<WorkflowInstance>
{
    public void Configure(EntityTypeBuilder<WorkflowInstance> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(i => i.CompanyId).IsRequired();
        builder.Property(i => i.EntityType).IsRequired().HasMaxLength(100);
        builder.Property(i => i.Status).HasConversion<int>().HasDefaultValue(WorkflowStatus.InProgress);
        builder.HasOne(i => i.Company).WithMany().HasForeignKey(i => i.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.WorkflowDefinition).WithMany(w => w.Instances).HasForeignKey(i => i.WorkflowDefinitionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(i => i.Approvals).WithOne(a => a.WorkflowInstance).HasForeignKey(a => a.WorkflowInstanceId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ApprovalConfiguration : IEntityTypeConfiguration<Approval>
{
    public void Configure(EntityTypeBuilder<Approval> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(a => a.CompanyId).IsRequired();
        builder.Property(a => a.Status).HasConversion<int>().HasDefaultValue(ApprovalStatus.Pending);
        builder.Property(a => a.Comments).HasMaxLength(1000);
        builder.HasOne(a => a.Company).WithMany().HasForeignKey(a => a.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.WorkflowInstance).WithMany(i => i.Approvals).HasForeignKey(a => a.WorkflowInstanceId).OnDelete(DeleteBehavior.Cascade);
    }
}
