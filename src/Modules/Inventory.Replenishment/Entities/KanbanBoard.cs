namespace OberstoneERP.Modules.Inventory.Replenishment.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a Kanban board for visual management of replenishment.
/// A board groups Kanban cards for a specific area, cell, or production line.
/// </summary>
public class KanbanBoard : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid WarehouseId { get; set; }

    /// <summary>Board name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Description.</summary>
    public string? Description { get; set; }

    /// <summary>Physical location of the board.</summary>
    public Guid? StorageBinId { get; set; }

    /// <summary>Type of Kanban system.</summary>
    public KanbanSystemType SystemType { get; set; } = KanbanSystemType.TwoBin;

    /// <summary>Maximum number of cards on this board.</summary>
    public int? MaxCards { get; set; }

    /// <summary>Current active card count.</summary>
    public int ActiveCardCount { get; set; }

    /// <summary>Indicates if the board is active.</summary>
    public bool IsActive { get; set; } = true;

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<KanbanCard> Cards { get; set; } = [];
}

public enum KanbanSystemType
{
    OneBin = 0,
    TwoBin = 1,
    MultiCard = 2,
    Electronic = 3,
    SupplierKanban = 4,
    ProductionKanban = 5,
    WithdrawalKanban = 6
}
