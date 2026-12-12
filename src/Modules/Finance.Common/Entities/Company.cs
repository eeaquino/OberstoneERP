namespace OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a company within a tenant.
/// A company is a legal entity with its own chart of accounts, fiscal periods, and financial reporting.
/// </summary>
public class Company : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? LegalName { get; set; }
    public string? TaxId { get; set; }
    public string? RegistrationNumber { get; set; }
    public string? AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string? City { get; set; }
    public string? StateProvince { get; set; }
    public string? PostalCode { get; set; }
    public string? CountryCode { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Website { get; set; }
    public Guid DefaultCurrencyId { get; set; }
    public int FiscalYearStartMonth { get; set; } = 1;
    public int FiscalYearStartDay { get; set; } = 1;
    public CostingMethod DefaultCostingMethod { get; set; } = CostingMethod.AverageCosting;
    public bool IsActive { get; set; } = true;

    // Navigation properties
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Currency DefaultCurrency { get; set; } = null!;
    public virtual ICollection<Site> Sites { get; set; } = [];
}

public enum CostingMethod
{
    StandardCosting = 0,
    AverageCosting = 1,
    MovingAverageCosting = 2,
    FIFO = 3,
    LIFO = 4,
    SpecificIdentification = 5
}