namespace OberstoneERP.Modules.Quality.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

public class QualityInspectionPlanTest : BaseEntity
{
    public Guid QualityInspectionPlanId { get; set; }
    public Guid QualityTestDefinitionId { get; set; }
    public int Sequence { get; set; }
    public decimal SampleSize { get; set; } = 1m;
    public SampleType SampleType { get; set; } = SampleType.FixedQuantity;
    public decimal? AqlCritical { get; set; }
    public decimal? AqlMajor { get; set; }
    public decimal? AqlMinor { get; set; }
    public bool IsMandatory { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual QualityInspectionPlan QualityInspectionPlan { get; set; } = null!;
    public virtual QualityTestDefinition QualityTestDefinition { get; set; } = null!;
}

public enum SampleType
{
    FixedQuantity = 0,
    Percentage = 1,
    OneHundredPercent = 2,
    AQL = 3
}
