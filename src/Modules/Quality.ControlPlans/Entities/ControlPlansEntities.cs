namespace OberstoneERP.Modules.Quality.ControlPlans.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Quality.Common.Entities;

public class ControlPlan : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid? ItemId { get; set; }
    public string? Revision { get; set; }
    public ControlPlanType PlanType { get; set; } = ControlPlanType.Production;
    public DateTime EffectiveDate { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<ControlPlanCharacteristic> Characteristics { get; set; } = [];
}

public class ControlPlanCharacteristic : BaseEntity
{
    public Guid ControlPlanId { get; set; }
    public Guid CompanyId { get; set; }
    public int Sequence { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? Specification { get; set; }
    public decimal? LowerSpecLimit { get; set; }
    public decimal? UpperSpecLimit { get; set; }
    public decimal? TargetValue { get; set; }
    public string? MeasurementMethod { get; set; }
    public int SampleSize { get; set; }
    public string? SampleFrequency { get; set; }
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ControlPlan ControlPlan { get; set; } = null!;
}

public class SamplingRule : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int LotSizeFrom { get; set; }
    public int LotSizeTo { get; set; }
    public int SampleSize { get; set; }
    public int AcceptanceNumber { get; set; }
    public int RejectionNumber { get; set; }
    public string? Standard { get; set; }
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}

public enum ControlPlanType { Prototype = 0, PreLaunch = 1, Production = 2 }
