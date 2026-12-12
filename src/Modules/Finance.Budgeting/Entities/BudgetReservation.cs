namespace OberstoneERP.Modules.Finance.Budgeting.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;
using OberstoneERP.Modules.Finance.Controlling.Entities;

/// <summary>
/// Represents a pre-encumbrance or encumbrance that reserves budget funds.
/// Used to prevent overspending before actual commitments (e.g., purchase requisitions).
/// </summary>
public class BudgetReservation : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? BudgetControlRuleId { get; set; }
    public string ReservationNumber { get; set; } = string.Empty;
    public DateTime ReservationDate { get; set; }
    public BudgetReservationType ReservationType { get; set; }
    public Guid AccountId { get; set; }
    public Guid? CostCenterId { get; set; }
    public Guid? ProfitCenterId { get; set; }
    public decimal Amount { get; set; }
    public decimal ReleasedAmount { get; set; }
    public decimal RemainingAmount => Amount - ReleasedAmount;
    public Guid CurrencyId { get; set; }
    public string? SourceDocumentType { get; set; }
    public Guid? SourceDocumentId { get; set; }
    public BudgetReservationStatus Status { get; set; } = BudgetReservationStatus.Active;
    public DateTime? ExpirationDate { get; set; }
    public Guid? RequestedBy { get; set; }
    public Guid? ApprovedBy { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual BudgetControlRule? BudgetControlRule { get; set; }
    public virtual Account Account { get; set; } = null!;
    public virtual CostCenter? CostCenter { get; set; }
    public virtual ProfitCenter? ProfitCenter { get; set; }
    public virtual Currency Currency { get; set; } = null!;
}

public enum BudgetReservationType
{
    PreEncumbrance = 0,
    Encumbrance = 1,
    Commitment = 2
}

public enum BudgetReservationStatus
{
    Active = 0,
    Released = 1,
    Consumed = 2,
    Expired = 3,
    Cancelled = 4
}