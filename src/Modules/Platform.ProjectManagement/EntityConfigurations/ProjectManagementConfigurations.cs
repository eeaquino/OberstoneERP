using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using OberstoneERP.Modules.Platform.ProjectManagement.Entities;

public class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(p => p.CompanyId).IsRequired();
        builder.Property(p => p.ProjectNumber).IsRequired().HasMaxLength(50);
        builder.HasIndex(p => new { p.CompanyId, p.ProjectNumber }).IsUnique();
        builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
        builder.Property(p => p.Description).HasMaxLength(3000);
        builder.Property(p => p.ProjectType).HasConversion<int>().HasDefaultValue(ProjectType.Internal);
        builder.Property(p => p.Status).HasConversion<int>().HasDefaultValue(ProjectStatus.Planned);
        builder.Property(p => p.Budget).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(p => p.ActualCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(p => p.ProgressPercent).HasColumnType("decimal(5,2)").HasDefaultValue(0m);
        builder.Property(p => p.IsActive).HasDefaultValue(true);
        builder.HasOne(p => p.Company).WithMany().HasForeignKey(p => p.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(p => p.Tasks).WithOne(t => t.Project).HasForeignKey(t => t.ProjectId).OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(p => p.Resources).WithOne(r => r.Project).HasForeignKey(r => r.ProjectId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class ProjectTaskConfiguration : IEntityTypeConfiguration<ProjectTask>
{
    public void Configure(EntityTypeBuilder<ProjectTask> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(t => t.CompanyId).IsRequired();
        builder.Property(t => t.TaskNumber).IsRequired().HasMaxLength(50);
        builder.Property(t => t.Name).IsRequired().HasMaxLength(300);
        builder.Property(t => t.Description).HasMaxLength(2000);
        builder.Property(t => t.PlannedHours).HasColumnType("decimal(10,2)").HasDefaultValue(0m);
        builder.Property(t => t.ActualHours).HasColumnType("decimal(10,2)").HasDefaultValue(0m);
        builder.Property(t => t.Status).HasConversion<int>().HasDefaultValue(OberstoneERP.Modules.Platform.ProjectManagement.Entities.TaskStatus.NotStarted);
        builder.HasOne(t => t.Company).WithMany().HasForeignKey(t => t.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.Project).WithMany(p => p.Tasks).HasForeignKey(t => t.ProjectId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(t => t.ParentTask).WithMany().HasForeignKey(t => t.ParentTaskId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class ProjectResourceConfiguration : IEntityTypeConfiguration<ProjectResource>
{
    public void Configure(EntityTypeBuilder<ProjectResource> builder)
    {
        builder.ConfigureBaseEntity();
        builder.Property(r => r.CompanyId).IsRequired();
        builder.Property(r => r.ResourceName).HasMaxLength(200);
        builder.Property(r => r.ResourceType).HasConversion<int>().HasDefaultValue(ResourceType.Labor);
        builder.Property(r => r.PlannedHours).HasColumnType("decimal(10,2)").HasDefaultValue(0m);
        builder.Property(r => r.ActualHours).HasColumnType("decimal(10,2)").HasDefaultValue(0m);
        builder.Property(r => r.HourlyRate).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.Property(r => r.TotalCost).HasColumnType("decimal(19,4)").HasDefaultValue(0m);
        builder.HasOne(r => r.Company).WithMany().HasForeignKey(r => r.CompanyId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.Project).WithMany(p => p.Resources).HasForeignKey(r => r.ProjectId).OnDelete(DeleteBehavior.Cascade);
    }
}
