namespace OberstoneERP.Modules.Quality.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

public class QualityTestOption : BaseEntity
{
    public Guid QualityTestDefinitionId { get; set; }
    public int Sequence { get; set; }
    public string Value { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public bool IsDefault { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual QualityTestDefinition QualityTestDefinition { get; set; } = null!;
}
