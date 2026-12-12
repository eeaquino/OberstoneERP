namespace OberstoneERP.Modules.Manufacturing.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a manufacturing resource — a machine, tool, fixture, or labor resource
/// that can be scheduled and consumed during production operations.
/// </summary>
public class Resource : BaseEntity
{
    public Guid CompanyId { get; set; }
    /// <summary>Canonical catalog UOM identity; legacy text is a compatibility display copy.</summary>
    public Guid? UomId { get; set; }
    public Guid? SiteId { get; set; }

    /// <summary>
    /// Unique resource code within the company (e.g., "CNC-01", "ASM-LINE-1").
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Display name of the resource.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>
    /// Type of resource: Machine, Labor, Tool, Fixture, WorkCenter.
    /// </summary>
    public ResourceType ResourceType { get; set; } = ResourceType.Machine;

    /// <summary>
    /// Optional primary resource group this resource belongs to.
    /// </summary>
    public Guid? PrimaryResourceGroupId { get; set; }

    /// <summary>
    /// Unit of measure for capacity (e.g., "HOUR", "MINUTE", "EACH").
    /// </summary>
    public string CapacityUom { get; set; } = "HOUR";

    /// <summary>
    /// Standard available capacity per day in the capacity UOM.
    /// </summary>
    public decimal DailyCapacity { get; set; }

    /// <summary>
    /// Efficiency factor (1.0 = 100%). Values &gt; 1 indicate above-standard performance.
    /// </summary>
    public decimal EfficiencyFactor { get; set; } = 1.0m;

    /// <summary>
    /// Utilization target (0.0–1.0). Accounts for expected downtime.
    /// </summary>
    public decimal UtilizationTarget { get; set; } = 0.85m;

    /// <summary>
    /// Hourly cost rate for this resource (used in cost roll-ups).
    /// </summary>
    public decimal HourlyCostRate { get; set; }

    /// <summary>
    /// Maximum number of concurrent operations this resource can handle.
    /// </summary>
    public int ConcurrentOperations { get; set; } = 1;

    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual ResourceGroup? PrimaryResourceGroup { get; set; }
    public virtual ICollection<ResourceCapability> ResourceCapabilities { get; set; } = [];
    public virtual ICollection<ResourceGroupAssignment> ResourceGroupAssignments { get; set; } = [];
}

public enum ResourceType
{
    Machine = 0,
    Labor = 1,
    Tool = 2,
    Fixture = 3,
    WorkCenter = 4,
    Other = 99
}
