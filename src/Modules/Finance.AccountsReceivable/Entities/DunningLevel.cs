namespace OberstoneERP.Modules.Finance.AccountsReceivable.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines a dunning level for collections management.
/// Each level specifies the timing, fee, and action taken when an invoice becomes overdue.
/// </summary>
public class DunningLevel : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int LevelNumber { get; set; }
    public int DaysAfterDueDate { get; set; }
    public decimal? DunningFee { get; set; }
    public decimal? InterestRatePercent { get; set; }
    public string? MessageTemplate { get; set; }
    public DunningAction Action { get; set; } = DunningAction.SendReminder;
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<DunningRunLine> DunningRunLines { get; set; } = [];
}

public enum DunningAction
{
    SendReminder = 0,
    SendWarning = 1,
    ChargeFee = 2,
    BlockOrders = 3,
    SendToCollections = 4,
    LegalAction = 5
}