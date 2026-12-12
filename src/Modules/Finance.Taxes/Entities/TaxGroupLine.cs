namespace OberstoneERP.Modules.Finance.Taxes.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a tax code within a tax group, with ordering for compound calculations.
/// </summary>
public class TaxGroupLine : BaseEntity
{
    public Guid TaxGroupId { get; set; }
    public Guid TaxCodeId { get; set; }
    public int Sequence { get; set; }
    public bool IsMandatory { get; set; } = true;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual TaxGroup TaxGroup { get; set; } = null!;
    public virtual TaxCode TaxCode { get; set; } = null!;
}