namespace OberstoneERP.Modules.Finance.Taxes.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a tax rule that overrides or fine-tunes tax determination
/// for specific item categories, customer groups, or transaction types.
/// </summary>
public class TaxRule : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid TaxCodeId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int Priority { get; set; }
    public TaxRuleScope Scope { get; set; }
    public TaxRuleAction Action { get; set; } = TaxRuleAction.Override;
    public decimal? OverrideRate { get; set; }
    public string? ItemCategoryFilter { get; set; }
    public string? CustomerGroupFilter { get; set; }
    public string? VendorGroupFilter { get; set; }
    public string? ProductCodeFilter { get; set; }
    public DateTime ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual TaxCode TaxCode { get; set; } = null!;
}

public enum TaxRuleScope
{
    All = 0,
    ItemCategory = 1,
    ProductCode = 2,
    CustomerGroup = 3,
    VendorGroup = 4,
    TransactionType = 5,
    Geography = 6
}

public enum TaxRuleAction
{
    Override = 0,
    Exempt = 1,
    AddAdditionalTax = 2,
    Substitute = 3
}