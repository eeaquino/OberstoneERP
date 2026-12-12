namespace OberstoneERP.Modules.Inventory.Costing.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;


/// <summary>
/// Represents a standard cost version for an item.
/// Supports multiple cost versions for different scenarios (current, planned, historical).
/// </summary>
public class StandardCostVersion : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid ItemId { get; set; }
    public Guid? CurrencyId { get; set; }
    public Guid? PolicyId { get; set; }
    public long PolicyVersion { get; set; }
    public long PartSourceVersion { get; set; }
    public Guid? BaseUomId { get; set; }

    /// <summary>Cost version identifier (e.g., "FY2026-Q3", "BUDGET-2026").</summary>
    public string VersionCode { get; set; } = string.Empty;

    /// <summary>Description of this cost version.</summary>
    public string? Description { get; set; }

    /// <summary>Type of cost version.</summary>
    public CostVersionType VersionType { get; set; } = CostVersionType.Current;

    /// <summary>Material cost component.</summary>
    public decimal MaterialCost { get; set; }

    /// <summary>Labor cost component.</summary>
    public decimal LaborCost { get; set; }

    /// <summary>Machine/overhead cost component.</summary>
    public decimal OverheadCost { get; set; }

    /// <summary>Subcontract cost component.</summary>
    public decimal SubcontractCost { get; set; }

    /// <summary>Freight/landed cost component.</summary>
    public decimal FreightCost { get; set; }

    /// <summary>Other miscellaneous cost component.</summary>
    public decimal OtherCost { get; set; }

    /// <summary>Total standard cost (sum of all components).</summary>
    public decimal TotalCost { get; set; }

    /// <summary>Effective date for this cost version.</summary>
    public DateTime EffectiveDate { get; set; }

    /// <summary>Expiration date (optional).</summary>
    public DateTime? ExpirationDate { get; set; }

    /// <summary>Status of the cost version.</summary>
    public CostVersionStatus Status { get; set; } = CostVersionStatus.Draft;

    /// <summary>Indicates if this version is currently active.</summary>
    public bool IsActive { get; set; }

    /// <summary>Approved by user ID.</summary>
    public Guid? ApprovedBy { get; set; }

    /// <summary>Date approved.</summary>
    public DateTime? ApprovedAt { get; set; }

    /// <summary>Notes or comments.</summary>
    public string? Notes { get; set; }

    // Navigation


}

public enum CostVersionType
{
    Current = 0,
    Planned = 1,
    Historical = 2,
    Budget = 3,
    Simulation = 4
}

public enum CostVersionStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Active = 3,
    Inactive = 4,
    Rejected = 5
}
