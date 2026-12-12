namespace OberstoneERP.Modules.HR.Payroll.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.HR.Common.Entities;

public class SalaryStructure : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public decimal BasicSalary { get; set; }
    public decimal? HousingAllowance { get; set; }
    public decimal? TransportAllowance { get; set; }
    public decimal? OtherAllowances { get; set; }
    public decimal TotalEarnings { get; set; }
    public bool IsActive { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public class PayrollRun : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string RunNumber { get; set; } = string.Empty;
    public Guid FiscalPeriodId { get; set; }
    public DateTime PayPeriodStart { get; set; }
    public DateTime PayPeriodEnd { get; set; }
    public DateTime PaymentDate { get; set; }
    public PayrollRunStatus Status { get; set; } = PayrollRunStatus.Draft;
    public int EmployeeCount { get; set; }
    public decimal TotalGross { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal TotalNetPay { get; set; }
    public decimal TotalEmployerCost { get; set; }
    public DateTime? PostedAt { get; set; }
    public Guid? PostedBy { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<PayrollLine> Lines { get; set; } = [];
    public virtual ICollection<PaySlip> PaySlips { get; set; } = [];
}

public class PayrollLine : BaseEntity
{
    public Guid PayrollRunId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? SalaryStructureId { get; set; }
    public decimal BasicPay { get; set; }
    public decimal Allowances { get; set; }
    public decimal OvertimePay { get; set; }
    public decimal Bonus { get; set; }
    public decimal GrossPay { get; set; }
    public decimal TaxDeduction { get; set; }
    public decimal SocialSecurity { get; set; }
    public decimal OtherDeductions { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal NetPay { get; set; }
    public decimal EmployerContribution { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual PayrollRun PayrollRun { get; set; } = null!;
}

public class PaySlip : BaseEntity
{
    public Guid PayrollRunId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid CompanyId { get; set; }
    public string SlipNumber { get; set; } = string.Empty;
    public decimal GrossPay { get; set; }
    public decimal NetPay { get; set; }
    public DateTime GeneratedAt { get; set; }
    public string? PdfStoragePath { get; set; }
    public bool IsDistributed { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual PayrollRun PayrollRun { get; set; } = null!;
}

public class Deduction : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid EmployeeId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DeductionType DeductionType { get; set; }
    public decimal Amount { get; set; }
    public decimal? Percentage { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public bool IsRecurring { get; set; } = true;
    public bool IsActive { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public enum PayrollRunStatus
{
    Draft = 0,
    Calculated = 1,
    Approved = 2,
    Posted = 3,
    Paid = 4
}

public enum DeductionType
{
    Tax = 0,
    SocialSecurity = 1,
    HealthInsurance = 2,
    Pension = 3,
    LoanRepayment = 4,
    Garnishment = 5,
    UnionDues = 6,
    Other = 7
}
