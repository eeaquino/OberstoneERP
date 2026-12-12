namespace OberstoneERP.Modules.Inventory.Replenishment.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Items.Entities;

/// <summary>
/// Records a replenishment event — when a replenishment order is generated
/// from a rule or Kanban signal.
/// </summary>
public class ReplenishmentEvent : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid ReplenishmentRuleId { get; set; }
    public Guid ItemId { get; set; }
    public Guid WarehouseId { get; set; }

    /// <summary>Event number (auto-generated).</summary>
    public string EventNumber { get; set; } = string.Empty;

    /// <summary>Status of the replenishment.</summary>
    public ReplenishmentEventStatus Status { get; set; } = ReplenishmentEventStatus.Generated;

    /// <summary>Trigger that caused this replenishment.</summary>
    public ReplenishmentTrigger Trigger { get; set; }

    /// <summary>Quantity to replenish.</summary>
    public decimal Quantity { get; set; }

    /// <summary>Date the event was generated.</summary>
    public DateTime GeneratedAt { get; set; }

    /// <summary>Date the replenishment is needed by.</summary>
    public DateTime? NeededByDate { get; set; }

    /// <summary>Date the replenishment was fulfilled.</summary>
    public DateTime? FulfilledAt { get; set; }

    /// <summary>Source type (Purchase Order, Transfer Order, Production Order).</summary>
    public string? SourceDocumentType { get; set; }

    /// <summary>Source document number.</summary>
    public string? SourceDocumentNumber { get; set; }

    /// <summary>Stock level that triggered the replenishment.</summary>
    public decimal? TriggerStockLevel { get; set; }

    /// <summary>Current stock level at time of generation.</summary>
    public decimal? CurrentStockLevel { get; set; }

    /// <summary>Linked Kanban card ID.</summary>
    public Guid? KanbanCardId { get; set; }

    /// <summary>Notes.</summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual ReplenishmentRule ReplenishmentRule { get; set; } = null!;
    public virtual Item Item { get; set; } = null!;
    public virtual KanbanCard? KanbanCard { get; set; }
}

public enum ReplenishmentEventStatus
{
    Generated = 0,
    PendingApproval = 1,
    Approved = 2,
    Released = 3,
    InProcess = 4,
    Fulfilled = 5,
    Cancelled = 6
}

public enum ReplenishmentTrigger
{
    BelowMin = 0,
    BelowReorderPoint = 1,
    KanbanSignal = 2,
    MRPPlannedOrder = 3,
    Manual = 4,
    DemandSpike = 5,
    Seasonality = 6
}
