namespace OberstoneERP.Modules.Quality.NonConformance.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

public class NonConformanceDisposition : BaseEntity
{
    public Guid NonConformanceId { get; set; }
    public DispositionType DispositionType { get; set; } = DispositionType.Sort;
    public Guid? DispositionedBy { get; set; }
    public DateTime? DispositionedAt { get; set; }
    public Guid? ReworkWorkOrderId { get; set; }
    public string? Instructions { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public bool IsFinal { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual NonConformance NonConformance { get; set; } = null!;
}

public enum DispositionType
{
    Scrap = 0,
    Rework = 1,
    Repair = 2,
    ReturnToVendor = 3,
    UseAsIs = 4,
    Downgrade = 5,
    Sort = 6
}
