namespace OberstoneERP.Modules.Sales.Orders.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Sales.Common.Entities;

/// <summary>
/// Represents a shipment / delivery against a sales order.
/// Tracks the physical fulfillment of goods to the customer.
/// </summary>
public class SalesShipment : BaseEntity
{
    /// <summary>
    /// Company.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Site.
    /// </summary>
    public Guid? SiteId { get; set; }

    /// <summary>
    /// Warehouse where goods were picked from.
    /// </summary>
    public Guid? WarehouseId { get; set; }

    /// <summary>
    /// Parent sales order.
    /// </summary>
    public Guid SalesOrderId { get; set; }

    /// <summary>
    /// Customer.
    /// </summary>
    public Guid CustomerId { get; set; }

    /// <summary>
    /// Unique shipment number.
    /// </summary>
    public string ShipmentNumber { get; set; } = string.Empty;

    /// <summary>
    /// Status of the shipment.
    /// </summary>
    public SalesShipmentStatus Status { get; set; } = SalesShipmentStatus.Draft;

    /// <summary>
    /// Date goods were shipped.
    /// </summary>
    public DateTime? ShipmentDate { get; set; }

    /// <summary>
    /// Estimated delivery date.
    /// </summary>
    public DateTime? EstimatedDeliveryDate { get; set; }

    /// <summary>
    /// Actual delivery date.
    /// </summary>
    public DateTime? ActualDeliveryDate { get; set; }

    /// <summary>
    /// Carrier / shipping company.
    /// </summary>
    public string? Carrier { get; set; }

    /// <summary>
    /// Tracking number.
    /// </summary>
    public string? TrackingNumber { get; set; }

    /// <summary>
    /// Shipping method.
    /// </summary>
    public Guid? ShippingMethodId { get; set; }

    /// <summary>
    /// Freight amount.
    /// </summary>
    public decimal FreightAmount { get; set; }

    /// <summary>
    /// Weight of the shipment.
    /// </summary>
    public decimal? Weight { get; set; }

    /// <summary>
    /// Weight unit of measure.
    /// </summary>
    public string? WeightUnitOfMeasure { get; set; }

    /// <summary>
    /// Number of packages / boxes.
    /// </summary>
    public int? PackageCount { get; set; }

    /// <summary>
    /// Person who shipped the goods.
    /// </summary>
    public Guid? ShippedBy { get; set; }

    /// <summary>
    /// Notes.
    /// </summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual SalesOrder SalesOrder { get; set; } = null!;
    public virtual Finance.AccountsReceivable.Entities.Customer Customer { get; set; } = null!;
    public virtual ICollection<SalesShipmentLine> Lines { get; set; } = [];
}
