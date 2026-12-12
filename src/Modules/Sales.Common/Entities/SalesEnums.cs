namespace OberstoneERP.Modules.Sales.Common.Entities;

/// <summary>
/// Status of a sales order.
/// </summary>
public enum SalesOrderStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Released = 3,
    PartiallyShipped = 4,
    Shipped = 5,
    PartiallyInvoiced = 6,
    Invoiced = 7,
    Closed = 8,
    Cancelled = 9,
    OnHold = 10
}

/// <summary>
/// Status of a sales quote.
/// </summary>
public enum SalesQuoteStatus
{
    Draft = 0,
    Sent = 1,
    Expired = 2,
    Accepted = 3,
    Rejected = 4,
    ConvertedToOrder = 5,
    Cancelled = 6
}

/// <summary>
/// Type of sales order.
/// </summary>
public enum SalesOrderType
{
    Standard = 0,
    Blanket = 1,
    CashSale = 2,
    Return = 3,
    Transfer = 4,
    DropShip = 5,
    BackOrder = 6
}

/// <summary>
/// Status of a sales shipment/delivery.
/// </summary>
public enum SalesShipmentStatus
{
    Draft = 0,
    Picked = 1,
    Packed = 2,
    Shipped = 3,
    Delivered = 4,
    PartiallyReturned = 5,
    Returned = 6,
    Cancelled = 7
}
