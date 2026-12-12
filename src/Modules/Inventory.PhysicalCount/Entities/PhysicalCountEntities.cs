namespace OberstoneERP.Modules.Inventory.PhysicalCount.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Entities;

public class PhysicalCount : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string CountNumber { get; set; } = string.Empty;
    public Guid WarehouseId { get; set; }
    public DateTime CountDate { get; set; }
    public CountStatus Status { get; set; } = CountStatus.Draft;
    public int TotalItems { get; set; }
    public int CountedItems { get; set; }
    public int VarianceItems { get; set; }
    public decimal TotalVarianceValue { get; set; }
    public string? Notes { get; set; }
    public DateTime? CompletedAt { get; set; }
    public Guid? CompletedBy { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<PhysicalCountLine> Lines { get; set; } = [];
}

public class PhysicalCountLine : BaseEntity
{
    public Guid PhysicalCountId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid ItemId { get; set; }
    public Guid? BinLocationId { get; set; }
    public string? LotNumber { get; set; }
    public decimal SystemQuantity { get; set; }
    public decimal? CountedQuantity { get; set; }
    public decimal? Variance { get; set; }
    public string? CounterName { get; set; }
    public DateTime? CountedAt { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual PhysicalCount PhysicalCount { get; set; } = null!;
}

public enum CountStatus { Draft = 0, InProgress = 1, Completed = 2, Reconciled = 3, Posted = 4 }
