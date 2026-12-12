namespace OberstoneERP.Modules.HR.Users.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a security role that can be assigned to users.
/// Roles are fully configurable by administrators at runtime — they are NOT a fixed enum.
/// Examples: "Administrator", "Accountant", "WarehouseManager", "ReadOnly", "Auditor", etc.
/// </summary>
public class Role : BaseEntity
{
    /// <summary>
    /// Unique role name within the tenant (e.g., "Administrator", "SalesManager").
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Optional description of what this role grants access to.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Whether this role is active and can be assigned to users.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Whether this is a system-defined role that cannot be deleted (only modified).
    /// </summary>
    public bool IsSystemRole { get; set; }

    /// <summary>
    /// Sort order for display in management screens.
    /// </summary>
    public int SortOrder { get; set; }

    // ── Navigation Properties ──

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual ICollection<UserRoleAssignment> UserAssignments { get; set; } = [];
}
