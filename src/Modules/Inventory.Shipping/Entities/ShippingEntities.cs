namespace OberstoneERP.Modules.Inventory.Shipping.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Entities;

public class Shipment : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string ShipmentNumber { get; set; } = string.Empty;
    public Guid? SalesOrderId { get; set; }
    public Guid WarehouseId { get; set; }
    public DateTime ShipmentDate { get; set; }
    public DateTime? EstimatedDelivery { get; set; }
    public Guid? CarrierId { get; set; }
    public string? TrackingNumber { get; set; }
    public ShipmentStatus Status { get; set; } = ShipmentStatus.Pending;
    public decimal TotalWeight { get; set; }
    public decimal TotalVolume { get; set; }
    public int PackageCount { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Carrier? Carrier { get; set; }
    public virtual ICollection<ShipmentLine> Lines { get; set; } = [];
}

public class ShipmentLine : BaseEntity
{
    public Guid ShipmentId { get; set; }
    public Guid CompanyId { get; set; }
    public int LineNumber { get; set; }
    public Guid ItemId { get; set; }
    public decimal Quantity { get; set; }
    public Guid? FromBinLocationId { get; set; }
    public string? LotNumber { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Shipment Shipment { get; set; } = null!;
}

public class Carrier : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? AccountNumber { get; set; }
    public string? ServiceLevel { get; set; }
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public enum ShipmentStatus { Pending = 0, Picking = 1, Packed = 2, Shipped = 3, Delivered = 4, Cancelled = 5 }
