namespace OberstoneERP.Modules.Sales.Invoicing.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Sales.Common.Entities;

public class SalesInvoice : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public Guid CustomerId { get; set; }
    public Guid? SalesOrderId { get; set; }
    public DateTime InvoiceDate { get; set; }
    public DateTime DueDate { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Draft;
    public decimal Subtotal { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal ShippingAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal BalanceDue { get; set; }
    public string? Notes { get; set; }
    public DateTime? PostedAt { get; set; }
    public Guid? PostedBy { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<InvoiceLine> Lines { get; set; } = [];
}

public class InvoiceLine : BaseEntity
{
    public Guid SalesInvoiceId { get; set; }
    public Guid CompanyId { get; set; }
    public int LineNumber { get; set; }
    public Guid? ItemId { get; set; }
    public string? Description { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal LineTotal { get; set; }
    public Guid? TaxCodeId { get; set; }
    public decimal TaxAmount { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual SalesInvoice SalesInvoice { get; set; } = null!;
}

public class CreditMemo : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string CreditMemoNumber { get; set; } = string.Empty;
    public Guid CustomerId { get; set; }
    public Guid? SalesInvoiceId { get; set; }
    public DateTime CreditDate { get; set; }
    public decimal TotalAmount { get; set; }
    public string? Reason { get; set; }
    public CreditMemoStatus Status { get; set; } = CreditMemoStatus.Draft;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public enum InvoiceStatus { Draft = 0, Posted = 1, Paid = 2, PartiallyPaid = 3, Overdue = 4, Void = 5, WrittenOff = 6 }
public enum CreditMemoStatus { Draft = 0, Applied = 1, Void = 2 }
