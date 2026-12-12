namespace OberstoneERP.Modules.Finance.AccountsPayable.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Finance.ChartOfAccounts.Entities;

/// <summary>
/// Represents a line item on an expense claim.
/// Each line captures a single expense item (meal, travel, supplies, etc.).
/// </summary>
public class ExpenseClaimLine : BaseEntity
{
    public Guid ExpenseClaimId { get; set; }
    public int LineNumber { get; set; }
    public DateTime ExpenseDate { get; set; }
    public ExpenseCategory ExpenseCategory { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public Guid AccountId { get; set; }
    public Guid? TaxCodeId { get; set; }
    public Guid? CostCenterId { get; set; }
    public Guid? ProfitCenterId { get; set; }
    public Guid? InternalOrderId { get; set; }
    public string? ReceiptNumber { get; set; }
    public bool ReceiptAttached { get; set; }
    public bool IsReimbursable { get; set; } = true;
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual ExpenseClaim ExpenseClaim { get; set; } = null!;
    public virtual Account Account { get; set; } = null!;
}

public enum ExpenseCategory
{
    Travel_Airfare = 0,
    Travel_Lodging = 1,
    Travel_Meals = 2,
    Travel_GroundTransport = 3,
    Travel_ParkingTolls = 4,
    Mileage = 5,
    Entertainment = 6,
    OfficeSupplies = 7,
    Training = 8,
    ProfessionalFees = 9,
    Telecommunications = 10,
    Shipping = 11,
    Other = 99
}