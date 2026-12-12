namespace OberstoneERP.Modules.Purchasing.Common.Entities;

/// <summary>
/// Status of a purchase order.
/// </summary>
public enum PurchaseOrderStatus
{
    Draft = 0,
    PendingApproval = 1,
    Approved = 2,
    Issued = 3,
    PartiallyReceived = 4,
    Received = 5,
    PartiallyInvoiced = 6,
    Invoiced = 7,
    Closed = 8,
    Cancelled = 9
}

/// <summary>
/// Status of a purchase quote / RFQ.
/// </summary>
public enum PurchaseQuoteStatus
{
    Draft = 0,
    Issued = 1,
    Received = 2,
    Shortlisted = 3,
    Awarded = 4,
    Rejected = 5,
    Expired = 6,
    Cancelled = 7
}

/// <summary>
/// Type of purchase order.
/// </summary>
public enum PurchaseOrderType
{
    Standard = 0,
    Blanket = 1,
    Contract = 2,
    DropShip = 3,
    Emergency = 4,
    Internal = 5
}

/// <summary>
/// Status of a purchase receipt.
/// </summary>
public enum PurchaseReceiptStatus
{
    Draft = 0,
    InTransit = 1,
    PartiallyReceived = 2,
    Received = 3,
    Inspected = 4,
    Rejected = 5,
    Returned = 6
}

/// <summary>
/// Type of vendor pricing agreement.
/// </summary>
public enum VendorPricingType
{
    Fixed = 0,
    DiscountPercent = 1,
    Tiered = 2,
    Contract = 3
}

/// <summary>
/// Status of an approved vendor item.
/// </summary>
public enum ApprovedVendorItemStatus
{
    Active = 0,
    Preferred = 1,
    Conditional = 2,
    Disqualified = 3,
    PendingApproval = 4
}

/// <summary>
/// Type of price list.
/// </summary>
public enum PriceListType
{
    Purchase = 0,
    Sales = 1,
    Internal = 2
}

/// <summary>
/// Status of a price list.
/// </summary>
public enum PriceListStatus
{
    Draft = 0,
    Active = 1,
    Expired = 2,
    Archived = 3
}
