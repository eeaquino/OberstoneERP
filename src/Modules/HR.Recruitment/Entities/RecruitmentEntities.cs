namespace OberstoneERP.Modules.HR.Recruitment.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.HR.Common.Entities;
using OberstoneERP.Modules.HR.Employees.Entities;

public class JobPosting : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string ReferenceNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Department { get; set; }
    public string? Location { get; set; }
    public EmploymentType EmploymentType { get; set; }
    public string? Description { get; set; }
    public string? Requirements { get; set; }
    public DateTime PostingDate { get; set; }
    public DateTime? ClosingDate { get; set; }
    public int? NumberOfPositions { get; set; }
    public JobPostingStatus Status { get; set; } = JobPostingStatus.Draft;
    public decimal? SalaryRangeMin { get; set; }
    public decimal? SalaryRangeMax { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<JobApplication> Applications { get; set; } = [];
}

public class JobApplication : BaseEntity
{
    public Guid JobPostingId { get; set; }
    public Guid CompanyId { get; set; }
    public string ApplicantFirstName { get; set; } = string.Empty;
    public string ApplicantLastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? ResumePath { get; set; }
    public string? CoverLetter { get; set; }
    public ApplicationStatus Status { get; set; } = ApplicationStatus.Received;
    public DateTime ApplicationDate { get; set; }
    public string? Source { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual JobPosting JobPosting { get; set; } = null!;
    public virtual ICollection<Interview> Interviews { get; set; } = [];
}

public class Interview : BaseEntity
{
    public Guid JobApplicationId { get; set; }
    public Guid CompanyId { get; set; }
    public DateTime ScheduledAt { get; set; }
    public string? InterviewerName { get; set; }
    public InterviewType InterviewType { get; set; }
    public InterviewResult? Result { get; set; }
    public string? Feedback { get; set; }
    public int? Rating { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual JobApplication JobApplication { get; set; } = null!;
}

public class OfferLetter : BaseEntity
{
    public Guid JobApplicationId { get; set; }
    public Guid CompanyId { get; set; }
    public DateTime OfferDate { get; set; }
    public decimal OfferedSalary { get; set; }
    public DateTime? ProposedStartDate { get; set; }
    public OfferStatus Status { get; set; } = OfferStatus.Sent;
    public DateTime? ResponseDate { get; set; }
    public string? Terms { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual JobApplication JobApplication { get; set; } = null!;
}

public enum JobPostingStatus { Draft = 0, Published = 1, Closed = 2, Cancelled = 3, Filled = 4 }
public enum ApplicationStatus { Received = 0, Screened = 1, Shortlisted = 2, Interviewed = 3, Offered = 4, Hired = 5, Rejected = 6, Withdrawn = 7 }
public enum InterviewType { Phone = 0, Video = 1, InPerson = 2, Technical = 3, Panel = 4 }
public enum InterviewResult { Passed = 0, Failed = 1, OnHold = 2 }
public enum OfferStatus { Draft = 0, Sent = 1, Accepted = 2, Declined = 3, Expired = 4 }
