namespace OberstoneERP.Modules.Purchasing.Contracts.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Purchasing.Common.Entities;

public class PurchaseContract : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string ContractNumber { get; set; } = string.Empty;
    public Guid VendorId { get; set; }
    public string? Description { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public decimal ContractValue { get; set; }
    public decimal ReleasedValue { get; set; }
    public ContractStatus Status { get; set; } = ContractStatus.Draft;
    public string? Terms { get; set; }
    public bool IsAutoRenewal { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<ContractLine> Lines { get; set; } = [];
    public virtual ICollection<ContractRelease> Releases { get; set; } = [];
}

public class ContractLine : BaseEntity
{
    public Guid PurchaseContractId { get; set; }
    public Guid CompanyId { get; set; }
    public int LineNumber { get; set; }
    public Guid? ItemId { get; set; }
    public string? Description { get; set; }
    public decimal ContractQuantity { get; set; }
    public decimal ReleasedQuantity { get; set; }
    public decimal UnitPrice { get; set; }
    public string? UnitOfMeasure { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual PurchaseContract PurchaseContract { get; set; } = null!;
}

public class ContractRelease : BaseEntity
{
    public Guid PurchaseContractId { get; set; }
    public Guid CompanyId { get; set; }
    public string ReleaseNumber { get; set; } = string.Empty;
    public DateTime ReleaseDate { get; set; }
    public decimal ReleasedValue { get; set; }
    public Guid? PurchaseOrderId { get; set; }
    public ReleaseStatus Status { get; set; } = ReleaseStatus.Draft;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual PurchaseContract PurchaseContract { get; set; } = null!;
}

public enum ContractStatus { Draft = 0, Active = 1, Expired = 2, Terminated = 3, Completed = 4 }
public enum ReleaseStatus { Draft = 0, Released = 1, Consumed = 2 }
