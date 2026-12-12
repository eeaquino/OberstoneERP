namespace OberstoneERP.Modules.Manufacturing.Transactions.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Manufacturing.WorkOrders.Entities;

/// <summary>
/// Header for material issue transactions to a work order.
/// Represents picking and issuing raw materials/components to the production floor.
/// </summary>
public class MaterialIssue : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }

    /// <summary>
    /// Unique issue transaction number (e.g., "MI-2026-0001").
    /// </summary>
    public string IssueNumber { get; set; } = string.Empty;

    /// <summary>
    /// The work order materials are being issued to.
    /// </summary>
    public Guid WorkOrderId { get; set; }

    /// <summary>
    /// Status: Draft, Picked, Issued, Partial, Reversed.
    /// </summary>
    public MaterialIssueStatus Status { get; set; } = MaterialIssueStatus.Draft;

    /// <summary>
    /// Type: ManualPick, Backflush, Return, Transfer.
    /// </summary>
    public MaterialIssueType IssueType { get; set; } = MaterialIssueType.ManualPick;

    /// <summary>
    /// Date the issue transaction occurred.
    /// </summary>
    public DateTime IssueDate { get; set; }

    /// <summary>
    /// Warehouse/location materials were issued from.
    /// </summary>
    public Guid? FromWarehouseId { get; set; }

    /// <summary>
    /// Location on the production floor (e.g., WIP location).
    /// </summary>
    public Guid? ToLocationId { get; set; }

    /// <summary>
    /// Person who performed the issue.
    /// </summary>
    public Guid? IssuedBy { get; set; }

    public string? Notes { get; set; }

    /// <summary>
    /// Whether this issue has been posted to inventory/GL.
    /// </summary>
    public bool IsPosted { get; set; }

    public DateTime? PostedAt { get; set; }

    public bool IsActive { get; set; } = true;

    // ── Navigation Properties ──
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual WorkOrder WorkOrder { get; set; } = null!;
    public virtual ICollection<MaterialIssueLine> IssueLines { get; set; } = [];
}

public enum MaterialIssueStatus
{
    Draft = 0,
    Picked = 1,
    Issued = 2,
    Partial = 3,
    Reversed = 4
}

public enum MaterialIssueType
{
    ManualPick = 0,
    Backflush = 1,
    Return = 2,
    Transfer = 3
}
