namespace OberstoneERP.Modules.HR.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents an organizational department within a company.
/// Departments can be hierarchical and may be scoped to a specific site (warehouse).
/// </summary>
public class Department : BaseEntity
{
    /// <summary>
    /// Company this department belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Optional site (warehouse) scope for company-specific department hierarchies.
    /// </summary>
    public Guid? SiteId { get; set; }

    /// <summary>
    /// Parent department for hierarchical organizational structures.
    /// </summary>
    public Guid? ParentDepartmentId { get; set; }

    /// <summary>
    /// Unique department code within the company.
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Display name of the department.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Optional description of the department's purpose.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Manager (Employee) responsible for this department.
    /// FK to Employee is established once HR.Employees module is loaded.
    /// </summary>
    public Guid? ManagerId { get; set; }

    /// <summary>
    /// Cost center directly assigned to this department (optional shortcut).
    /// For more complex assignments, use DepartmentCostCenterAssignment.
    /// </summary>
    public Guid? DefaultCostCenterId { get; set; }

    /// <summary>
    /// Hierarchical level (0 = root level).
    /// </summary>
    public int Level { get; set; }

    /// <summary>
    /// Materialized path for hierarchy traversal (e.g., "/1/3/7/").
    /// </summary>
    public string? HierarchyPath { get; set; }

    /// <summary>
    /// Whether this department is active.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Sort order for display purposes.
    /// </summary>
    public int SortOrder { get; set; }

    // ── Navigation Properties ──

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual Department? ParentDepartment { get; set; }
    public virtual ICollection<Department> ChildDepartments { get; set; } = [];
}
