namespace OberstoneERP.Modules.Manufacturing.Engineering.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;


public class EngineeringChangeOrder : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string ECONumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public ECOType ChangeType { get; set; } = ECOType.Revision;
    public ECOStatus Status { get; set; } = ECOStatus.Draft;
    public ECOPriority Priority { get; set; } = ECOPriority.Normal;
    public DateTime? EffectiveDate { get; set; }
    public string? Reason { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<ECOLine> Lines { get; set; } = [];
}

public class ECOLine : BaseEntity
{
    public Guid ECOId { get; set; }
    public Guid CompanyId { get; set; }
    public int LineNumber { get; set; }
    public Guid ItemId { get; set; }
    public string? ChangeDescription { get; set; }
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public ECOLineType LineType { get; set; } = ECOLineType.BOMChange;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual EngineeringChangeOrder ECO { get; set; } = null!;
}

public class EngineeringChangeNotice : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string NoticeNumber { get; set; } = string.Empty;
    public Guid? ECOId { get; set; }
    public DateTime NoticeDate { get; set; }
    public string? Summary { get; set; }
    public DateTime? ImplementationDate { get; set; }
    public bool IsDistributed { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public enum ECOType { Revision = 0, Deviation = 1, Substitution = 2, Disposition = 3 }
public enum ECOStatus { Draft = 0, UnderReview = 1, Approved = 2, Implemented = 3, Rejected = 4 }
public enum ECOPriority { Low = 0, Normal = 1, High = 2, Critical = 3 }
public enum ECOLineType { BOMChange = 0, RoutingChange = 1, DrawingChange = 2, SpecificationChange = 3 }
