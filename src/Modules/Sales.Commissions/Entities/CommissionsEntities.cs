namespace OberstoneERP.Modules.Sales.Commissions.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Sales.Common.Entities;

public class CommissionPlan : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public CommissionBasis Basis { get; set; } = CommissionBasis.Revenue;
    public decimal CommissionRate { get; set; }
    public decimal? MinimumThreshold { get; set; }
    public decimal? MaximumPayout { get; set; }
    public bool IsTiered { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public class CommissionCalculation : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid CommissionPlanId { get; set; }
    public Guid SalesPersonId { get; set; }
    public Guid FiscalPeriodId { get; set; }
    public decimal BaseAmount { get; set; }
    public decimal CommissionAmount { get; set; }
    public decimal AdjustmentAmount { get; set; }
    public decimal TotalCommission { get; set; }
    public CommissionStatus Status { get; set; } = CommissionStatus.Calculated;
    public DateTime? PaidAt { get; set; }
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual CommissionPlan CommissionPlan { get; set; } = null!;
}

public class CommissionPayment : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid SalesPersonId { get; set; }
    public DateTime PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.BankTransfer;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public enum CommissionBasis { Revenue = 0, GrossMargin = 1, UnitsSold = 2, NewCustomers = 3 }
public enum CommissionStatus { Calculated = 0, Approved = 1, Paid = 2, Disputed = 3 }
public enum PaymentMethod { BankTransfer = 0, Check = 1, Payroll = 2 }
