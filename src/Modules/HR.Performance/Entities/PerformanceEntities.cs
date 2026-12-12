namespace OberstoneERP.Modules.HR.Performance.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.HR.Common.Entities;

public class PerformanceReview : BaseEntity
{
    public Guid EmployeeId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid? ReviewerId { get; set; }
    public DateTime ReviewPeriodStart { get; set; }
    public DateTime ReviewPeriodEnd { get; set; }
    public DateTime ReviewDate { get; set; }
    public ReviewType ReviewType { get; set; } = ReviewType.Annual;
    public decimal OverallRating { get; set; }
    public string? Strengths { get; set; }
    public string? Improvements { get; set; }
    public string? EmployeeComments { get; set; }
    public string? ReviewerComments { get; set; }
    public ReviewStatus Status { get; set; } = ReviewStatus.InProgress;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<Goal> Goals { get; set; } = [];
}

public class Goal : BaseEntity
{
    public Guid? PerformanceReviewId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid CompanyId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal? TargetValue { get; set; }
    public decimal? ActualValue { get; set; }
    public GoalWeight? Weight { get; set; }
    public GoalStatus Status { get; set; } = GoalStatus.NotStarted;
    public DateTime StartDate { get; set; }
    public DateTime? DueDate { get; set; }
    public DateTime? CompletedAt { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual PerformanceReview? PerformanceReview { get; set; }
}

public class KPI : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Unit { get; set; }
    public decimal? TargetValue { get; set; }
    public decimal? MinimumValue { get; set; }
    public decimal? MaximumValue { get; set; }
    public bool IsActive { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public enum ReviewType { Probation = 0, Quarterly = 1, SemiAnnual = 2, Annual = 3, ProjectBased = 4 }
public enum ReviewStatus { InProgress = 0, SelfAssessmentComplete = 1, ManagerReviewComplete = 2, Finalized = 3, Acknowledged = 4 }
public enum GoalStatus { NotStarted = 0, InProgress = 1, Achieved = 2, Exceeded = 3, NotAchieved = 4 }
public enum GoalWeight { Low = 0, Medium = 1, High = 2, Critical = 3 }
