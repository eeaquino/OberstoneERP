namespace OberstoneERP.Modules.Finance.Taxes.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Records a tax audit initiated by a tax authority.
/// Tracks the audit scope, findings, assessments, and resolution.
/// </summary>
public class TaxAudit : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? TaxCodeId { get; set; }
    public Guid? TaxJurisdictionId { get; set; }
    public string AuditNumber { get; set; } = string.Empty;
    public string AuditAuthority { get; set; } = string.Empty;
    public string? AuditorName { get; set; }
    public string? AuditorContact { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public DateTime? PeriodStartDate { get; set; }
    public DateTime? PeriodEndDate { get; set; }
    public TaxAuditScope AuditScope { get; set; } = TaxAuditScope.Comprehensive;
    public string? ScopeDescription { get; set; }
    public decimal? InitialAssessmentAmount { get; set; }
    public decimal? FinalAssessmentAmount { get; set; }
    public decimal? PenaltyAmount { get; set; }
    public decimal? InterestAmount { get; set; }
    public decimal? PaidAmount { get; set; }
    public TaxAuditStatus Status { get; set; } = TaxAuditStatus.NoticeReceived;
    public DateTime? ResolutionDate { get; set; }
    public string? ResolutionNotes { get; set; }
    public Guid? AssignedTo { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual TaxCode? TaxCode { get; set; }
    public virtual TaxJurisdiction? TaxJurisdiction { get; set; }
}

public enum TaxAuditScope
{
    Comprehensive = 0,
    Limited = 1,
    SpecificIssue = 2,
    DeskAudit = 3
}

public enum TaxAuditStatus
{
    NoticeReceived = 0,
    InProgress = 1,
    FindingsIssued = 2,
    AssessmentReceived = 3,
    UnderAppeal = 4,
    Settled = 5,
    Closed = 6
}