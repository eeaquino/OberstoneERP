namespace OberstoneERP.Modules.Inventory.Costing.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// User-defined cost adjustment type that determines the GL accounting behavior.
/// Each type maps to a specific offset GL account — when a cost adjustment is posted,
/// inventory value is moved from the inventory GL to the type's designated offset account.
///
/// Examples: "Scrap Write-Off → Scrap Expense GL", "Revaluation → Revaluation Reserve GL",
/// "Damage → Damaged Goods Expense GL", "Theft → Inventory Shrinkage GL".
/// </summary>
public class CostAdjustmentType : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>Unique type code within the company (e.g., "SCRAP", "REVAL", "DAMAGE").</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Display name (e.g., "Scrap Write-Off").</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Description of when this adjustment type should be used.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// Direction of the inventory value change.
    /// Decrease: inventory value goes down, offset GL is debited (e.g., scrap, damage).
    /// Increase: inventory value goes up, offset GL is credited (e.g., revaluation up).
    /// </summary>
    public AdjustmentDirection Direction { get; set; } = AdjustmentDirection.Decrease;

    /// <summary>
    /// Legacy compatibility GL offset scalar, retained unchanged for historical data.
    /// Setup never writes or publishes this value: Finance.ItemAccounting owns new mapping authority.
    /// Historical direction intent remains decrease offset debit / inventory credit, increase the reverse.
    /// </summary>
    public Guid DefaultOffsetAccountId { get; set; }

    /// <summary>Indicates if adjustments of this type require approval before posting.</summary>
    public bool RequiresApproval { get; set; } = true;

    /// <summary>Future adjustment execution requires a reason; setup stores policy only.</summary>
    public bool RequiresReason { get; set; } = true;

    /// <summary>Authenticated catalog archive audit reason; never a journal instruction.</summary>
    public string? ArchiveReason { get; set; }

    /// <summary>Indicates if this type can be used for physical inventory adjustments.</summary>
    public bool AllowPhysicalInventory { get; set; } = true;

    /// <summary>Indicates if this type can be used for cycle count adjustments.</summary>
    public bool AllowCycleCount { get; set; } = true;

    /// <summary>Indicates if this type can be used for manual adjustments.</summary>
    public bool AllowManualAdjustment { get; set; } = true;

    /// <summary>Sort order for UIs.</summary>
    public int SortOrder { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation

}

/// <summary>
/// Direction of the inventory value change for the adjustment.
/// </summary>
public enum AdjustmentDirection
{
    /// <summary>Inventory value decreases. Offset GL is debited, Inventory GL is credited.</summary>
    Decrease = 0,

    /// <summary>Inventory value increases. Inventory GL is debited, Offset GL is credited.</summary>
    Increase = 1
}
