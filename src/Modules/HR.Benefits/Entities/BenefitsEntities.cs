namespace OberstoneERP.Modules.HR.Benefits.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.HR.Common.Entities;

public class BenefitPlan : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public BenefitPlanType PlanType { get; set; }
    public string? Description { get; set; }
    public decimal? EmployerContribution { get; set; }
    public decimal? EmployeeContribution { get; set; }
    public int? EligibilityMonths { get; set; }
    public string? ProviderName { get; set; }
    public bool IsActive { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<BenefitEnrollment> Enrollments { get; set; } = [];
}

public class BenefitEnrollment : BaseEntity
{
    public Guid BenefitPlanId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid CompanyId { get; set; }
    public DateTime EnrollmentDate { get; set; }
    public DateTime? EffectiveDate { get; set; }
    public DateTime? TerminationDate { get; set; }
    public EnrollmentStatus Status { get; set; } = EnrollmentStatus.Active;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual BenefitPlan BenefitPlan { get; set; } = null!;
    public virtual ICollection<BenefitClaim> Claims { get; set; } = [];
}

public class BenefitClaim : BaseEntity
{
    public Guid BenefitEnrollmentId { get; set; }
    public Guid CompanyId { get; set; }
    public DateTime ClaimDate { get; set; }
    public decimal ClaimAmount { get; set; }
    public decimal? ApprovedAmount { get; set; }
    public ClaimStatus Status { get; set; } = ClaimStatus.Submitted;
    public string? Description { get; set; }
    public string? RejectionReason { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual BenefitEnrollment BenefitEnrollment { get; set; } = null!;
}

public enum BenefitPlanType
{
    HealthInsurance = 0,
    Dental = 1,
    Vision = 2,
    LifeInsurance = 3,
    RetirementPlan = 4,
    FlexibleSpendingAccount = 5,
    EmployeeStockPurchase = 6,
    WellnessProgram = 7
}

public enum EnrollmentStatus
{
    Pending = 0,
    Active = 1,
    Suspended = 2,
    Terminated = 3
}

public enum ClaimStatus
{
    Submitted = 0,
    UnderReview = 1,
    Approved = 2,
    Rejected = 3,
    Paid = 4
}
