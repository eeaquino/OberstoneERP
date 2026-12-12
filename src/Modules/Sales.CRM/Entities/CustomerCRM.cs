namespace OberstoneERP.Modules.Sales.CRM.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// CRM extension for a customer, supplementing the core Customer entity
/// from Accounts Receivable with sales-specific data such as sales rep assignment,
/// customer category, lead source, industry classification, and relationship tracking.
/// </summary>
public class CustomerCRM : BaseEntity
{
    /// <summary>
    /// Reference to the core Customer entity in Accounts Receivable.
    /// </summary>
    public Guid CustomerId { get; set; }

    /// <summary>
    /// Company this record belongs to.
    /// </summary>
    public Guid CompanyId { get; set; }

    /// <summary>
    /// Primary sales representative assigned to this customer.
    /// </summary>
    public Guid? SalesRepId { get; set; }

    /// <summary>
    /// Secondary / backup sales representative.
    /// </summary>
    public Guid? SecondarySalesRepId { get; set; }

    /// <summary>
    /// Customer service representative.
    /// </summary>
    public Guid? CustomerServiceRepId { get; set; }

    /// <summary>
    /// Territory or region.
    /// </summary>
    public Guid? TerritoryId { get; set; }

    /// <summary>
    /// Industry classification (e.g., "Manufacturing", "Healthcare", "Retail").
    /// </summary>
    public string? Industry { get; set; }

    /// <summary>
    /// Standard Industry Classification code.
    /// </summary>
    public string? SICCode { get; set; }

    /// <summary>
    /// North American Industry Classification System code.
    /// </summary>
    public string? NAICSCode { get; set; }

    /// <summary>
    /// Annual revenue range or estimate.
    /// </summary>
    public string? AnnualRevenue { get; set; }

    /// <summary>
    /// Number of employees range or estimate.
    /// </summary>
    public string? EmployeeCount { get; set; }

    /// <summary>
    /// How the customer was acquired (e.g., "Trade Show", "Referral", "Website", "Cold Call").
    /// </summary>
    public string? LeadSource { get; set; }

    /// <summary>
    /// Customer lifecycle stage.
    /// </summary>
    public CustomerLifecycleStage LifecycleStage { get; set; } = CustomerLifecycleStage.Active;

    /// <summary>
    /// Customer tier / classification (e.g., "Platinum", "Gold", "Silver", "Bronze").
    /// </summary>
    public string? CustomerTier { get; set; }

    /// <summary>
    /// Date the customer relationship started.
    /// </summary>
    public DateTime? CustomerSince { get; set; }

    /// <summary>
    /// Date of last contact / interaction.
    /// </summary>
    public DateTime? LastContactDate { get; set; }

    /// <summary>
    /// Date of last sales activity.
    /// </summary>
    public DateTime? LastActivityDate { get; set; }

    /// <summary>
    /// Next scheduled follow-up date.
    /// </summary>
    public DateTime? NextFollowUpDate { get; set; }

    /// <summary>
    /// Total lifetime value of purchases.
    /// </summary>
    public decimal LifetimeValue { get; set; }

    /// <summary>
    /// Year-to-date sales value.
    /// </summary>
    public decimal YearToDateSales { get; set; }

    /// <summary>
    /// Prior year sales value.
    /// </summary>
    public decimal PriorYearSales { get; set; }

    /// <summary>
    /// Average days to pay invoices.
    /// </summary>
    public decimal? AverageDaysToPay { get; set; }

    /// <summary>
    /// Total number of orders placed.
    /// </summary>
    public int TotalOrders { get; set; }

    /// <summary>
    /// Date of last order.
    /// </summary>
    public DateTime? LastOrderDate { get; set; }

    /// <summary>
    /// Customer satisfaction score / rating.
    /// </summary>
    public string? SatisfactionRating { get; set; }

    /// <summary>
    /// Whether the customer is on a marketing mailing list.
    /// </summary>
    public bool MarketingOptIn { get; set; }

    /// <summary>
    /// Whether the customer has signed an NDA.
    /// </summary>
    public bool NDASigned { get; set; }

    /// <summary>
    /// NDA expiry date.
    /// </summary>
    public DateTime? NDAExpiryDate { get; set; }

    /// <summary>
    /// Whether the customer has a signed contract / service agreement.
    /// </summary>
    public bool HasContract { get; set; }

    /// <summary>
    /// Contract reference number.
    /// </summary>
    public string? ContractReference { get; set; }

    /// <summary>
    /// Contract start date.
    /// </summary>
    public DateTime? ContractStartDate { get; set; }

    /// <summary>
    /// Contract end date.
    /// </summary>
    public DateTime? ContractEndDate { get; set; }

    /// <summary>
    /// General CRM notes about this customer.
    /// </summary>
    public string? Notes { get; set; }

    // Navigation properties
    public virtual Finance.AccountsReceivable.Entities.Customer Customer { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

/// <summary>
/// Customer lifecycle stage for CRM tracking.
/// </summary>
public enum CustomerLifecycleStage
{
    Lead = 0,
    Prospect = 1,
    Negotiation = 2,
    Active = 3,
    AtRisk = 4,
    Churned = 5,
    Reactivated = 6
}
