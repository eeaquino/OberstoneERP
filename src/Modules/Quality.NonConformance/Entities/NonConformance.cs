namespace OberstoneERP.Modules.Quality.NonConformance.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Quality.Inspections.Entities;

public class NonConformance : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }
    public string NcrNumber { get; set; } = string.Empty;
    public Guid? QualityInspectionResultId { get; set; }
    public NcrSourceType SourceType { get; set; } = NcrSourceType.InspectionResult;
    public Guid? SourceId { get; set; }
    public Guid? ItemId { get; set; }
    public Guid? LotSerialId { get; set; }
    public decimal Quantity { get; set; }
    public NonConformanceSeverity Severity { get; set; } = NonConformanceSeverity.Major;
    public string? DefectCode { get; set; }
    public string Description { get; set; } = string.Empty;
    public Guid? DetectedBy { get; set; }
    public DateTime DetectedAt { get; set; } = DateTime.UtcNow;
    public NcrStatus Status { get; set; } = NcrStatus.Open;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Site? Site { get; set; }
    public virtual QualityInspectionResult? QualityInspectionResult { get; set; }
    public virtual ICollection<NonConformanceDisposition> Dispositions { get; set; } = [];
}

public enum NcrSourceType
{
    InspectionResult = 0,
    StockAudit = 1,
    PurchaseReceipt = 2,
    CustomerReturn = 3,
    Internal = 4
}

public enum NonConformanceSeverity
{
    Critical = 0,
    Major = 1,
    Minor = 2
}

public enum NcrStatus
{
    Open = 0,
    UnderReview = 1,
    Dispositioned = 2,
    Closed = 3,
    Cancelled = 4
}
