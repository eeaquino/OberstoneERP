namespace OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines a structured financial report template (Balance Sheet, P&L, Cash Flow Statement).
/// Contains the report structure, row definitions, and format specifications.
/// </summary>
public class FinancialReportDefinition : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public FinancialReportType ReportType { get; set; }
    public string ReportStructureJson { get; set; } = "{}";
    public bool IsSystemReport { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public enum FinancialReportType
{
    BalanceSheet = 0,
    IncomeStatement = 1,
    CashFlowStatement = 2,
    TrialBalance = 3,
    GeneralLedger = 4,
    AgingReport = 5,
    TaxReport = 6,
    Custom = 99
}