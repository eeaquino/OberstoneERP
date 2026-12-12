namespace OberstoneERP.Modules.Quality.Inspections.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Quality.Common.Entities;

public class QualityInspection : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }
    public Guid QualityInspectionPlanId { get; set; }
    public string InspectionNumber { get; set; } = string.Empty;
    public InspectionSourceType SourceType { get; set; } = InspectionSourceType.WorkOrderOperation;
    public Guid? SourceId { get; set; }
    public Guid? SourceLineId { get; set; }
    public Guid? ItemId { get; set; }
    public Guid? LotSerialId { get; set; }
    public decimal InspectedQuantity { get; set; }
    public decimal PassedQuantity { get; set; }
    public decimal FailedQuantity { get; set; }
    public InspectionStatus Status { get; set; } = InspectionStatus.Pending;
    public Guid? InspectedBy { get; set; }
    public DateTime? InspectedAt { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual QualityInspectionPlan QualityInspectionPlan { get; set; } = null!;
    public virtual ICollection<QualityInspectionResult> Results { get; set; } = [];
}

public enum InspectionSourceType
{
    WorkOrderOperation = 0,
    WorkOrderFinal = 1,
    OperationMaterial = 2,
    StockItem = 3,
    PurchaseReceipt = 4
}

public enum InspectionStatus
{
    Pending = 0,
    InProgress = 1,
    Completed = 2,
    Closed = 3
}
