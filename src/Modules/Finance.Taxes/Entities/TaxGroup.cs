namespace OberstoneERP.Modules.Finance.Taxes.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a group of tax codes that are applied together.
/// E.g., a "Standard Sales Tax" group might include federal 5% + state 4% = 9%.
/// </summary>
public class TaxGroup : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsCompound { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<TaxGroupLine> Lines { get; set; } = [];
}