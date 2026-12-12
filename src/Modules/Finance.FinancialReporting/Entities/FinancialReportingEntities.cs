namespace OberstoneERP.Modules.Finance.FinancialReporting.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;

public class FinancialReport : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public FinancialReportType ReportType { get; set; }
    public Guid? ReportTemplateId { get; set; }
    public Guid FiscalYearId { get; set; }
    public Guid? FiscalPeriodId { get; set; }
    public DateTime GeneratedAt { get; set; }
    public Guid? GeneratedBy { get; set; }
    public ReportStatus Status { get; set; } = ReportStatus.Draft;
    public string? Notes { get; set; }
    public decimal TotalAssets { get; set; }
    public decimal TotalLiabilities { get; set; }
    public decimal TotalEquity { get; set; }
    public decimal NetIncome { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ReportTemplate? ReportTemplate { get; set; }
    public virtual ICollection<ReportLine> Lines { get; set; } = [];
}

public class ReportLine : BaseEntity
{
    public Guid FinancialReportId { get; set; }
    public Guid CompanyId { get; set; }
    public int LineNumber { get; set; }
    public string? AccountRangeFrom { get; set; }
    public string? AccountRangeTo { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal? ComparativeAmount { get; set; }
    public ReportLineType LineType { get; set; } = ReportLineType.Detail;
    public int IndentLevel { get; set; }
    public bool IsBold { get; set; }
    public bool IsTotal { get; set; }
    public string? Formula { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual FinancialReport FinancialReport { get; set; } = null!;
}

public class ReportTemplate : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public FinancialReportType ReportType { get; set; }
    public string? HeaderSection { get; set; }
    public string? FooterSection { get; set; }
    public bool IsSystem { get; set; }
    public bool IsActive { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<FinancialReport> Reports { get; set; } = [];
}

public enum FinancialReportType
{
    BalanceSheet = 0,
    ProfitAndLoss = 1,
    CashFlow = 2,
    TrialBalance = 3,
    GeneralLedger = 4,
    AgedReceivables = 5,
    AgedPayables = 6
}

public enum ReportStatus
{
    Draft = 0,
    Final = 1,
    Published = 2
}

public enum ReportLineType
{
    Header = 0,
    Detail = 1,
    Total = 2,
    SubTotal = 3,
    Spacer = 4
}
