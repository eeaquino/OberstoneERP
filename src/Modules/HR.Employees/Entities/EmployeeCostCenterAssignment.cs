namespace OberstoneERP.Modules.HR.Employees.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.Controlling.Entities;

/// <summary>
/// Assigns an employee to a cost center, optionally with an allocation percentage
/// and validity period. Supports split cost center assignments for an employee.
/// </summary>
public class EmployeeCostCenterAssignment : BaseEntity
{
    /// <summary>
    /// Company this assignment belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// The employee assigned to a cost center.
    /// </summary>
    public Guid EmployeeId { get; set; }

    /// <summary>
    /// The cost center the employee is assigned to.
    /// </summary>
    public Guid CostCenterId { get; set; }

    /// <summary>
    /// Percentage of the employee's cost allocated to this cost center (0–100).
    /// Allows splitting an employee across multiple cost centers.
    /// </summary>
    public decimal AllocationPercentage { get; set; } = 100m;

    /// <summary>
    /// Date from which this assignment is effective.
    /// </summary>
    public DateTime ValidFrom { get; set; }

    /// <summary>
    /// Date until which this assignment is effective (null = indefinite).
    /// </summary>
    public DateTime? ValidTo { get; set; }

    /// <summary>
    /// Whether this assignment is currently active.
    /// </summary>
    public bool IsActive { get; set; } = true;

    // ── Navigation Properties ──

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Employee Employee { get; set; } = null!;
    public virtual CostCenter CostCenter { get; set; } = null!;
}
