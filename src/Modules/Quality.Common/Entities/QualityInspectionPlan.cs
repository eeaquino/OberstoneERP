namespace OberstoneERP.Modules.Quality.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

public class QualityInspectionPlan : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public InspectionPlanType InspectionType { get; set; } = InspectionPlanType.InProcess;
    // Business revision label; optimistic concurrency is mapped separately by the shared foundation.
    public new string Version { get; set; } = "1.0";
    public PlanStatus Status { get; set; } = PlanStatus.Draft;
    public DateTime RevisionDate { get; set; } = DateTime.UtcNow;
    public string? RevisionNotes { get; set; }
    public bool IsActive { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<QualityInspectionPlanTest> PlanTests { get; set; } = [];
}

public enum InspectionPlanType
{
    Incoming = 0,
    InProcess = 1,
    Final = 2,
    Stock = 3,
    Return = 4
}

public enum PlanStatus
{
    Draft = 0,
    Active = 1,
    Superseded = 2
}
