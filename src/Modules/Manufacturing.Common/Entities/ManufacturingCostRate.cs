using OberstoneERP.Setup;
namespace OberstoneERP.Modules.Manufacturing.Common.Entities;

/// <summary>Explicit nominal manufacturing rate-version authority; entirely separate from legacy Resource.HourlyCostRate.</summary>
public sealed class ManufacturingCostRate : SetupEntity
{
    public string TargetKind { get; set; } = "";
    public Guid TargetId { get; set; }
    public string RateKind { get; set; } = "";
    public Guid CurrencyId { get; set; }
    public decimal AmountPerHour { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
    public string Status { get; set; } = "Draft";
    public Guid? ClonedFromId { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public Guid? ApprovedBy { get; set; }
    public long ApprovedCurrencyVersion { get; set; }
    public long ApprovedTargetVersion { get; set; }
    public long ApprovedCompanyVersion { get; set; }
    public long? ApprovedSiteVersion { get; set; }
}
/// <summary>Tuple arbitration row: every approved activation/archive advances this token in the same transaction as the rate/outbox.</summary>
public sealed class ManufacturingCostRateGuard : SetupEntity
{
    public string TargetKind { get; set; } = "";
    public Guid TargetId { get; set; }
    public string RateKind { get; set; } = "";
    public Guid CurrencyId { get; set; }
}
