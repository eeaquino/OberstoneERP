namespace OberstoneERP.Modules.Finance.AccountsReceivable.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a customer statement generated periodically.
/// Summarizes invoices, payments, and credit notes for a given period.
/// </summary>
public class CustomerStatement : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid? StatementRunId { get; set; }
    public string StatementNumber { get; set; } = string.Empty;
    public DateTime StatementDate { get; set; }
    public DateTime PeriodStartDate { get; set; }
    public DateTime PeriodEndDate { get; set; }
    public decimal OpeningBalance { get; set; }
    public decimal TotalInvoices { get; set; }
    public decimal TotalCreditNotes { get; set; }
    public decimal TotalPayments { get; set; }
    public decimal ClosingBalance { get; set; }
    public Guid CurrencyId { get; set; }
    public CustomerStatementStatus Status { get; set; } = CustomerStatementStatus.Generated;
    public DateTime? SentDate { get; set; }
    public string? SentToEmail { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Customer Customer { get; set; } = null!;
    public virtual StatementRun? StatementRun { get; set; }
    public virtual Currency Currency { get; set; } = null!;
}

public enum CustomerStatementStatus
{
    Draft = 0,
    Generated = 1,
    Sent = 2,
    Acknowledged = 3,
    Disputed = 4
}