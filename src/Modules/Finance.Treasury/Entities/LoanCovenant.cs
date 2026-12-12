namespace OberstoneERP.Modules.Finance.Treasury.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a loan covenant that must be monitored for compliance.
/// </summary>
public class LoanCovenant : BaseEntity
{
    public Guid LoanId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public CovenantType CovenantType { get; set; }
    public string? Description { get; set; }
    public decimal ThresholdValue { get; set; }
    public string? MeasurementFormula { get; set; }
    public CovenantFrequency TestingFrequency { get; set; } = CovenantFrequency.Quarterly;
    public DateTime? NextTestDate { get; set; }
    public DateTime? LastTestDate { get; set; }
    public CovenantComplianceStatus ComplianceStatus { get; set; } = CovenantComplianceStatus.NotTested;
    public decimal? LatestActualValue { get; set; }
    public string? Notes { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Loan Loan { get; set; } = null!;
}

public enum CovenantType
{
    DebtServiceCoverageRatio = 0,
    CurrentRatio = 1,
    DebtToEquityRatio = 2,
    MinimumLiquidity = 3,
    InterestCoverageRatio = 4,
    MaximumLeverage = 5,
    Other = 99
}

public enum CovenantFrequency
{
    Monthly = 0,
    Quarterly = 1,
    SemiAnnually = 2,
    Annually = 3
}

public enum CovenantComplianceStatus
{
    NotTested = 0,
    Compliant = 1,
    Breach = 2,
    Waived = 3
}