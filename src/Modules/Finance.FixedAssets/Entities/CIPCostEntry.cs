namespace OberstoneERP.Modules.Finance.FixedAssets.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a cost entry accumulated against a Construction-In-Progress asset.
/// Each entry captures costs (materials, labor, overhead) added to the CIP.
/// </summary>
public class CIPCostEntry : BaseEntity
{
    public Guid CIPAssetId { get; set; }
    public DateTime CostDate { get; set; }
    public string Description { get; set; } = string.Empty;
    public CIPCostType CostType { get; set; }
    public decimal Amount { get; set; }
    public Guid CurrencyId { get; set; }
    public decimal ExchangeRate { get; set; } = 1;
    public decimal FunctionalAmount { get; set; }
    public Guid? VendorId { get; set; }
    public string? VendorInvoiceNumber { get; set; }
    public Guid? JournalEntryId { get; set; }
    public string? Reference { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual CIPAsset CIPAsset { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
}

public enum CIPCostType
{
    Material = 0,
    Labor = 1,
    Overhead = 2,
    Contractor = 3,
    Permit_Fee = 4,
    Interest = 5,
    Other = 99
}