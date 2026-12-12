namespace OberstoneERP.Modules.Quality.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

public class QualityTestDefinition : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public QualityTestType TestType { get; set; } = QualityTestType.Numeric;
    public string? UnitOfMeasure { get; set; }
    public decimal? MinimumValue { get; set; }
    public decimal? MaximumValue { get; set; }
    public decimal? TargetValue { get; set; }
    public int? DecimalPlaces { get; set; } = 2;
    public bool IsActive { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<QualityTestOption> Options { get; set; } = [];
}

public enum QualityTestType
{
    Numeric = 0,
    Text = 1,
    Boolean = 2,
    RadioOption = 3,
    MultipleSelect = 4
}
