namespace OberstoneERP.Modules.HR.Training.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.HR.Common.Entities;

public class TrainingCourse : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public TrainingCategory Category { get; set; } = TrainingCategory.Technical;
    public int DurationHours { get; set; }
    public decimal? CostPerAttendee { get; set; }
    public string? Provider { get; set; }
    public bool IsMandatory { get; set; }
    public int? RenewalMonths { get; set; }
    public bool IsActive { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<TrainingSession> Sessions { get; set; } = [];
}

public class TrainingSession : BaseEntity
{
    public Guid TrainingCourseId { get; set; }
    public Guid CompanyId { get; set; }
    public DateTime ScheduledDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string? Location { get; set; }
    public string? Instructor { get; set; }
    public int MaxAttendees { get; set; }
    public int EnrolledCount { get; set; }
    public TrainingSessionStatus Status { get; set; } = TrainingSessionStatus.Scheduled;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual TrainingCourse TrainingCourse { get; set; } = null!;
    public virtual ICollection<TrainingEnrollment> Enrollments { get; set; } = [];
}

public class TrainingEnrollment : BaseEntity
{
    public Guid TrainingSessionId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid CompanyId { get; set; }
    public DateTime EnrolledAt { get; set; }
    public EnrollmentCompletionStatus CompletionStatus { get; set; } = EnrollmentCompletionStatus.Enrolled;
    public decimal? Score { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? Comments { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual TrainingSession TrainingSession { get; set; } = null!;
}

public enum TrainingCategory { Technical = 0, Safety = 1, Compliance = 2, Leadership = 3, SoftSkills = 4, Onboarding = 5 }
public enum TrainingSessionStatus { Scheduled = 0, InProgress = 1, Completed = 2, Cancelled = 3 }
public enum EnrollmentCompletionStatus { Enrolled = 0, Attended = 1, Completed = 2, Failed = 3, NoShow = 4 }
