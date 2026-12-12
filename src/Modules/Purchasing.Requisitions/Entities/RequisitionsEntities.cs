namespace OberstoneERP.Modules.Purchasing.Requisitions.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Purchasing.Common.Entities;

public class PurchaseRequisition : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string RequisitionNumber { get; set; } = string.Empty;
    public Guid RequesterId { get; set; }
    public DateTime RequestDate { get; set; }
    public DateTime? RequiredDate { get; set; }
    public RequisitionStatus Status { get; set; } = RequisitionStatus.Draft;
    public string? Justification { get; set; }
    public Guid? CostCenterId { get; set; }
    public decimal TotalAmount { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<RequisitionLine> Lines { get; set; } = [];
    public virtual ICollection<RequisitionApproval> Approvals { get; set; } = [];
}

public class RequisitionLine : BaseEntity
{
    public Guid PurchaseRequisitionId { get; set; }
    public Guid CompanyId { get; set; }
    public int LineNumber { get; set; }
    public Guid? ItemId { get; set; }
    public string? Description { get; set; }
    public decimal Quantity { get; set; }
    public string? UnitOfMeasure { get; set; }
    public decimal? EstimatedUnitPrice { get; set; }
    public decimal? EstimatedTotal { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual PurchaseRequisition PurchaseRequisition { get; set; } = null!;
}

public class RequisitionApproval : BaseEntity
{
    public Guid PurchaseRequisitionId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid? ApproverId { get; set; }
    public int ApprovalLevel { get; set; }
    public ApprovalStatus Status { get; set; } = ApprovalStatus.Pending;
    public DateTime? ActionDate { get; set; }
    public string? Comments { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual PurchaseRequisition PurchaseRequisition { get; set; } = null!;
}

public enum RequisitionStatus { Draft = 0, PendingApproval = 1, Approved = 2, Rejected = 3, Converted = 4, Cancelled = 5 }
public enum ApprovalStatus { Pending = 0, Approved = 1, Rejected = 2 }
