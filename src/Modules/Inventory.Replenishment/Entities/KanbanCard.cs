namespace OberstoneERP.Modules.Inventory.Replenishment.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Items.Entities;

/// <summary>
/// Represents a Kanban card in a Kanban replenishment system.
/// Kanban cards signal the need for replenishment when inventory is consumed.
/// </summary>
public class KanbanCard : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid ReplenishmentRuleId { get; set; }
    public Guid ItemId { get; set; }

    /// <summary>Unique card number.</summary>
    public string CardNumber { get; set; } = string.Empty;

    /// <summary>Current status of the card.</summary>
    public KanbanCardStatus Status { get; set; } = KanbanCardStatus.Empty;

    /// <summary>Quantity this card represents.</summary>
    public decimal Quantity { get; set; }

    /// <summary>Current bin location of the card.</summary>
    public Guid? CurrentBinId { get; set; }

    /// <summary>Source bin (where replenishment comes from).</summary>
    public Guid? SourceBinId { get; set; }

    /// <summary>Destination bin (where replenishment goes to).</summary>
    public Guid? DestinationBinId { get; set; }

    /// <summary>Date the card entered current status.</summary>
    public DateTime StatusChangedAt { get; set; }

    /// <summary>Date the replenishment was requested.</summary>
    public DateTime? RequestedAt { get; set; }

    /// <summary>Date the replenishment was fulfilled.</summary>
    public DateTime? FulfilledAt { get; set; }

    /// <summary>Linked replenishment order/purchase order number.</summary>
    public string? ReplenishmentReference { get; set; }

    /// <summary>Cycle count — how many times this card has been used.</summary>
    public int CycleCount { get; set; }

    /// <summary>Indicates if this card is in emergency/fast-track mode.</summary>
    public bool IsEmergency { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual ReplenishmentRule ReplenishmentRule { get; set; } = null!;
    public virtual Item Item { get; set; } = null!;
}

public enum KanbanCardStatus
{
    /// <summary>Card is on the board, waiting to be filled.</summary>
    Empty = 0,

    /// <summary>Replenishment has been requested.</summary>
    Requested = 1,

    /// <summary>Replenishment is in process (being picked/manufactured).</summary>
    InProcess = 2,

    /// <summary>Card is full — inventory available.</summary>
    Full = 3,

    /// <summary>Card is in transit between locations.</summary>
    InTransit = 4,

    /// <summary>Card is blocked/on hold.</summary>
    Blocked = 5,

    /// <summary>Card is retired.</summary>
    Retired = 6
}
