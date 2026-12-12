namespace OberstoneERP.Modules.Quality.CAPA.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Quality.Common.Entities;

public class CorrectiveAction : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string CAPANumber { get; set; } = string.Empty;
    public Guid? NonConformanceId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? RootCause { get; set; }
    public CAPAType CAPAType { get; set; } = CAPAType.Corrective;
    public CAPAStatus Status { get; set; } = CAPAStatus.Open;
    public CAPAPriority Priority { get; set; } = CAPAPriority.Medium;
    public Guid? AssignedTo { get; set; }
    public DateTime? DueDate { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? VerificationMethod { get; set; }
    public bool IsVerified { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public class CAPAInvestigation : BaseEntity
{
    public Guid CAPAId { get; set; }
    public Guid CompanyId { get; set; }
    public string? InvestigationMethod { get; set; }
    public string? Findings { get; set; }
    public string? RootCauseAnalysis { get; set; }
    public DateTime? InvestigationDate { get; set; }
    public Guid? InvestigatorId { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual CorrectiveAction CAPA { get; set; } = null!;
}

public enum CAPAType { Corrective = 0, Preventive = 1 }
public enum CAPAStatus { Open = 0, UnderInvestigation = 1, ActionDefined = 2, Implemented = 3, Verified = 4, Closed = 5 }
public enum CAPAPriority { Low = 0, Medium = 1, High = 2, Critical = 3 }
