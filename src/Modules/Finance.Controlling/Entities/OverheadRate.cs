namespace OberstoneERP.Modules.Finance.Controlling.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines overhead absorption rates for applying overhead to products or cost objects.
/// </summary>
public class OverheadRate : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public OverheadRateType RateType { get; set; }
    public decimal RateValue { get; set; }
    public Guid? CostCenterId { get; set; }
    public Guid? CostElementId { get; set; }
    public DateTime ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }
    public virtual CostCenter? CostCenter { get; set; }
    public virtual CostElement? CostElement { get; set; }
}

public enum OverheadRateType
{
    PercentageOfDirectLabor = 0,
    PercentageOfDirectMaterial = 1,
    RatePerLaborHour = 2,
    RatePerMachineHour = 3,
    RatePerUnit = 4,
    FixedAmount = 5
}