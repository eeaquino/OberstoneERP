namespace OberstoneERP.Modules.Finance.Taxes.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a tax jurisdiction (geographic authority) that levies tax.
/// E.g., federal government, state, county, city.
/// </summary>
public class TaxJurisdiction : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public TaxJurisdictionLevel Level { get; set; }
    public string? CountryCode { get; set; }
    public string? StateProvinceCode { get; set; }
    public string? CountyCode { get; set; }
    public string? CityCode { get; set; }
    public string? TaxAuthorityName { get; set; }
    public string? TaxAuthorityContact { get; set; }
    public string? TaxRegistrationNumber { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public bool IsActive { get; set; } = true;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<TaxCode> TaxCodes { get; set; } = [];
}

public enum TaxJurisdictionLevel
{
    Federal = 0,
    State = 1,
    County = 2,
    City = 3,
    District = 4,
    Other = 99
}