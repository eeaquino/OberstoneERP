namespace OberstoneERP.Modules.HR.Employees.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.HR.Common.Entities;

/// <summary>
/// Represents an employee of the organization.
/// Not all employees are ERP users — the User entity links to Employee when applicable.
/// </summary>
public class Employee : BaseEntity
{
    /// <summary>
    /// Company this employee belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Primary site (warehouse) this employee is assigned to.
    /// </summary>
    public Guid? SiteId { get; set; }

    /// <summary>
    /// Unique employee number within the company.
    /// </summary>
    public string EmployeeNumber { get; set; } = string.Empty;

    /// <summary>
    /// First/given name.
    /// </summary>
    public string FirstName { get; set; } = string.Empty;

    /// <summary>
    /// Last/family name.
    /// </summary>
    public string LastName { get; set; } = string.Empty;

    /// <summary>
    /// Middle name (optional).
    /// </summary>
    public string? MiddleName { get; set; }

    /// <summary>
    /// Preferred display name (e.g., "Bob" for "Robert").
    /// </summary>
    public string? PreferredName { get; set; }

    /// <summary>
    /// Date of birth.
    /// </summary>
    public DateTime? DateOfBirth { get; set; }

    /// <summary>
    /// Gender.
    /// </summary>
    public Gender Gender { get; set; }

    /// <summary>
    /// Primary email address.
    /// </summary>
    public string? Email { get; set; }

    /// <summary>
    /// Work phone number.
    /// </summary>
    public string? Phone { get; set; }

    /// <summary>
    /// Mobile / cell phone number.
    /// </summary>
    public string? Mobile { get; set; }

    /// <summary>
    /// Date the employee was hired.
    /// </summary>
    public DateTime HireDate { get; set; }

    /// <summary>
    /// Date of termination, if applicable.
    /// </summary>
    public DateTime? TerminationDate { get; set; }

    /// <summary>
    /// Primary department assignment.
    /// </summary>
    public Guid? DepartmentId { get; set; }

    /// <summary>
    /// Current job title / position.
    /// </summary>
    public Guid? JobTitleId { get; set; }

    /// <summary>
    /// Direct manager / supervisor (self-referencing).
    /// </summary>
    public Guid? ManagerId { get; set; }

    /// <summary>
    /// Type of employment.
    /// </summary>
    public EmploymentType EmploymentType { get; set; }

    /// <summary>
    /// Current employment status.
    /// </summary>
    public EmploymentStatus EmploymentStatus { get; set; } = EmploymentStatus.Active;

    /// <summary>
    /// Whether the employee record is active.
    /// </summary>
    public bool IsActive { get; set; } = true;

    // ── Navigation Properties ──

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual Department? Department { get; set; }
    public virtual JobTitle? JobTitle { get; set; }
    public virtual Employee? Manager { get; set; }
    public virtual ICollection<Employee> Subordinates { get; set; } = [];
    public virtual ICollection<EmployeeCostCenterAssignment> CostCenterAssignments { get; set; } = [];
}

/// <summary>
/// Gender options for employees.
/// </summary>
public enum Gender
{
    NotSpecified = 0,
    Male = 1,
    Female = 2,
    NonBinary = 3
}

/// <summary>
/// Type of employment relationship.
/// </summary>
public enum EmploymentType
{
    FullTime = 0,
    PartTime = 1,
    Contract = 2,
    Temporary = 3,
    Intern = 4,
    Consultant = 5
}

/// <summary>
/// Current employment status.
/// </summary>
public enum EmploymentStatus
{
    Active = 0,
    OnLeave = 1,
    Suspended = 2,
    Terminated = 3,
    Retired = 4
}
