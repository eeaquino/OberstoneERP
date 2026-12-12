using OberstoneERP.Setup;
using System.Text.Json.Serialization;
namespace OberstoneERP.Modules.Manufacturing.Common.Setup;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class CostRateWrite
{
    public string TargetKind { get; set; } = "";
    public Guid TargetId { get; set; }
    public string RateKind { get; set; } = "";
    public Guid CurrencyId { get; set; }
    [JsonRequired]
    public decimal AmountPerHour { get; set; }
    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }
}
public sealed class CostRateSearch
{
    public string? Search { get; set; }
    public string? TargetKind { get; set; }
    public Guid? TargetId { get; set; }
    public string? RateKind { get; set; }
    public Guid? CurrencyId { get; set; }
    public string? Status { get; set; }
    public DateOnly? EffectiveDate { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}
public sealed class CostRateHydrate { public Guid[] Ids { get; set; } = []; }
public sealed record CostRateTarget(Guid Id, string Kind, string Code, string Name, long Version, bool IsActive, Guid? SiteId = null, ReferenceState? SiteState = null)
{
    public bool IsEligible => Version > 0 && IsActive && (SiteState == null || SiteState.Status == "Observed");
}
public sealed record CostRateCurrency(Guid Id, string? Code, string? Name, int? DecimalPlaces, ReferenceState State);
public sealed record CostRateView(Guid Id, long Version, string TargetKind, Guid TargetId, string RateKind, Guid CurrencyId, decimal AmountPerHour, DateOnly EffectiveFrom, DateOnly? EffectiveTo, string Status, bool IsActive, Guid? ClonedFromId, CostRateTarget Target, CostRateCurrency Currency, ReferenceState Company, ValidationResult Validation, DateTimeOffset CreatedAt, DateTimeOffset ModifiedAt, Guid CreatedBy, Guid ModifiedBy, CostRateApproval? Approval = null)
{
    public bool IsSelectable => Status == "Approved" && IsActive && Validation.IsReady;
}
public sealed record CostRateApproval(DateTimeOffset ApprovedAt, Guid ApprovedBy, long CurrencyVersion, long TargetVersion, long CompanyVersion, long? SiteVersion);
public sealed record CostRateValidation(ValidationResult Validation, CostRateTarget Target, CostRateCurrency Currency, ReferenceState Company);
public sealed class CostRateExportRequest { public int Page { get; set; } = 1; public int PageSize { get; set; } = 25; }
