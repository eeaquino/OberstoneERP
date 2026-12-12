namespace OberstoneERP.Modules.Sales.Shipping.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Sales.Common.Entities;

public class SalesDelivery : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string DeliveryNumber { get; set; } = string.Empty;
    public Guid? SalesOrderId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid WarehouseId { get; set; }
    public DateTime DeliveryDate { get; set; }
    public DateTime? ShipDate { get; set; }
    public DateTime? EstimatedArrival { get; set; }
    public string? TrackingNumber { get; set; }
    public DeliveryStatus Status { get; set; } = DeliveryStatus.Pending;
    public string? ShipToAddress { get; set; }
    public string? Notes { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<DeliveryLine> Lines { get; set; } = [];
}

public class DeliveryLine : BaseEntity
{
    public Guid SalesDeliveryId { get; set; }
    public Guid CompanyId { get; set; }
    public int LineNumber { get; set; }
    public Guid ItemId { get; set; }
    public decimal Quantity { get; set; }
    public Guid? FromBinLocationId { get; set; }
    public string? LotNumber { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual SalesDelivery SalesDelivery { get; set; } = null!;
}

public enum DeliveryStatus { Pending = 0, Picked = 1, Packed = 2, Shipped = 3, Delivered = 4, Cancelled = 5 }
