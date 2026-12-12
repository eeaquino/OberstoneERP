namespace OberstoneERP.Modules.Quality.Inspections.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Quality.Common.Entities;

public class QualityInspectionResult : BaseEntity
{
    public Guid QualityInspectionId { get; set; }
    public Guid QualityInspectionPlanTestId { get; set; }
    public Guid QualityTestDefinitionId { get; set; }
    public InspectionResultType ResultType { get; set; } = InspectionResultType.Pending;
    public decimal? NumericValue { get; set; }
    public string? TextValue { get; set; }
    public bool? BooleanValue { get; set; }
    public string? SelectedOptionIds { get; set; }
    public bool IsConforming { get; set; } = true;
    public string? Notes { get; set; }
    public Guid? RecordedBy { get; set; }
    public DateTime? RecordedAt { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual QualityInspection QualityInspection { get; set; } = null!;
    public virtual QualityInspectionPlanTest QualityInspectionPlanTest { get; set; } = null!;
    public virtual QualityTestDefinition QualityTestDefinition { get; set; } = null!;
}

public enum InspectionResultType
{
    Pending = 0,
    Pass = 1,
    Fail = 2,
    NotApplicable = 3
}
