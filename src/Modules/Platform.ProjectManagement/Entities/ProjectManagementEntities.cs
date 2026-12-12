namespace OberstoneERP.Modules.Platform.ProjectManagement.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;

public class Project : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string ProjectNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public ProjectType ProjectType { get; set; } = ProjectType.Internal;
    public ProjectStatus Status { get; set; } = ProjectStatus.Planned;
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public Guid? ProjectManagerId { get; set; }
    public Guid? CustomerId { get; set; }
    public decimal Budget { get; set; }
    public decimal ActualCost { get; set; }
    public decimal ProgressPercent { get; set; }
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<ProjectTask> Tasks { get; set; } = [];
    public virtual ICollection<ProjectResource> Resources { get; set; } = [];
}

public class ProjectTask : BaseEntity
{
    public Guid ProjectId { get; set; }
    public Guid CompanyId { get; set; }
    public string TaskNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid? ParentTaskId { get; set; }
    public Guid? AssignedTo { get; set; }
    public DateTime? PlannedStart { get; set; }
    public DateTime? PlannedEnd { get; set; }
    public DateTime? ActualStart { get; set; }
    public DateTime? ActualEnd { get; set; }
    public decimal PlannedHours { get; set; }
    public decimal ActualHours { get; set; }
    public TaskStatus Status { get; set; } = TaskStatus.NotStarted;
    public int Priority { get; set; } = 2;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Project Project { get; set; } = null!;
    public virtual ProjectTask? ParentTask { get; set; }
}

public class ProjectResource : BaseEntity
{
    public Guid ProjectId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid? EmployeeId { get; set; }
    public string? ResourceName { get; set; }
    public ResourceType ResourceType { get; set; } = ResourceType.Labor;
    public decimal PlannedHours { get; set; }
    public decimal ActualHours { get; set; }
    public decimal HourlyRate { get; set; }
    public decimal TotalCost { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Project Project { get; set; } = null!;
}

public enum ProjectType { Internal = 0, Customer = 1, RAndD = 2, Capital = 3, Maintenance = 4 }
public enum ProjectStatus { Planned = 0, InProgress = 1, OnHold = 2, Completed = 3, Cancelled = 4 }
public enum TaskStatus { NotStarted = 0, InProgress = 1, Completed = 2, Blocked = 3, Cancelled = 4 }
public enum ResourceType { Labor = 0, Equipment = 1, Material = 2, ExternalService = 3 }
