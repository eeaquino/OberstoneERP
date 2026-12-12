namespace OberstoneERP.Modules.HR.Employees.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.Controlling.Entities;
using OberstoneERP.Modules.HR.Common.Entities;

/// <summary>
/// Assigns a department to a cost center, optionally with an allocation percentage
/// and validity period. Supports split cost center assignments for a department.
/// </summary>
public class DepartmentCostCenterAssignment : BaseEntity
{
    /// <summary>
    /// Company this assignment belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// The department assigned to a cost center.
    /// </summary>
    public Guid DepartmentId { get; set; }

    /// <summary>
    /// The cost center the department is assigned to.
    /// </summary>
    public Guid CostCenterId { get; set; }

    /// <summary>
    /// Percentage of the department's costs allocated to this cost center (0–100).
    /// Allows splitting a department across multiple cost centers.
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
    public virtual Department Department { get; set; } = null!;
    public virtual CostCenter CostCenter { get; set; } = null!;
}
