namespace OberstoneERP.Modules.Finance.Intercompany.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Links a company to a consolidation group with ownership and method details.
/// </summary>
public class ConsolidationGroupCompany : BaseEntity
{
    public Guid ConsolidationGroupId { get; set; }
    public Guid CompanyId { get; set; }
    public decimal OwnershipPercent { get; set; } = 100;
    public decimal VotingRightsPercent { get; set; } = 100;
    public ConsolidationMethod ConsolidationMethod { get; set; } = ConsolidationMethod.Full;
    public DateTime? AcquisitionDate { get; set; }
    public decimal? Goodwill { get; set; }
    public decimal? MinorityInterest { get; set; }
    public DateTime? DisposalDate { get; set; }
    public bool IsActive { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual ConsolidationGroup ConsolidationGroup { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}
