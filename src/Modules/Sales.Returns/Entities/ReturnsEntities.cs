namespace OberstoneERP.Modules.Sales.Returns.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Sales.Common.Entities;

public class RMA : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string RMANumber { get; set; } = string.Empty;
    public Guid CustomerId { get; set; }
    public Guid? SalesOrderId { get; set; }
    public DateTime RequestDate { get; set; }
    public DateTime? AuthorizationDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public RMAStatus Status { get; set; } = RMAStatus.Pending;
    public ReturnReason ReturnReason { get; set; }
    public string? CustomerReason { get; set; }
    public string? InternalNotes { get; set; }
    public bool IsRefund { get; set; }
    public bool IsReplacement { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<SalesReturn> Returns { get; set; } = [];
}

public class SalesReturn : BaseEntity
{
    public Guid RMAId { get; set; }
    public Guid CompanyId { get; set; }
    public string ReturnNumber { get; set; } = string.Empty;
    public Guid CustomerId { get; set; }
    public Guid WarehouseId { get; set; }
    public DateTime ReturnDate { get; set; }
    public ReturnStatus Status { get; set; } = ReturnStatus.Received;
    public decimal TotalAmount { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual RMA RMA { get; set; } = null!;
    public virtual ICollection<ReturnLine> Lines { get; set; } = [];
}

public class ReturnLine : BaseEntity
{
    public Guid SalesReturnId { get; set; }
    public Guid CompanyId { get; set; }
    public int LineNumber { get; set; }
    public Guid ItemId { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal LineTotal { get; set; }
    public ReturnDisposition Disposition { get; set; } = ReturnDisposition.ReturnToStock;
    public string? Reason { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual SalesReturn SalesReturn { get; set; } = null!;
}

public enum RMAStatus { Pending = 0, Authorized = 1, Denied = 2, Expired = 3 }
public enum ReturnReason { Defective = 0, Damaged = 1, WrongItem = 2, NotAsDescribed = 3, LateDelivery = 4, CustomerRemorse = 5, Other = 6 }
public enum ReturnStatus { Received = 0, Inspected = 1, Accepted = 2, Rejected = 3 }
public enum ReturnDisposition { ReturnToStock = 0, Scrap = 1, ReturnToVendor = 2, Rework = 3 }
