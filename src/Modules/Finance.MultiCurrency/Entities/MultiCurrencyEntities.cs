namespace OberstoneERP.Modules.Finance.MultiCurrency.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;

public class CurrencyExchangeRate : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid FromCurrencyId { get; set; }
    public Guid ToCurrencyId { get; set; }
    public DateTime EffectiveDate { get; set; }
    public decimal Rate { get; set; }
    public ExchangeRateType RateType { get; set; } = ExchangeRateType.Spot;
    public string? Source { get; set; }
    public bool IsActive { get; set; } = true;

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Currency FromCurrency { get; set; } = null!;
    public virtual Currency ToCurrency { get; set; } = null!;
}

public class CurrencyRevaluation : BaseEntity
{
    public Guid CompanyId { get; set; }
    public DateTime RevaluationDate { get; set; }
    public Guid CurrencyId { get; set; }
    public decimal RevaluationRate { get; set; }
    public RevaluationType RevaluationType { get; set; } = RevaluationType.PeriodEnd;
    public decimal TotalGainLoss { get; set; }
    public RevaluationStatus Status { get; set; } = RevaluationStatus.Draft;
    public string? Notes { get; set; }
    public DateTime? PostedAt { get; set; }
    public Guid? PostedBy { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Currency Currency { get; set; } = null!;
    public virtual ICollection<RevaluationLine> Lines { get; set; } = [];
}

public class RevaluationLine : BaseEntity
{
    public Guid RevaluationId { get; set; }
    public Guid CompanyId { get; set; }
    public Guid AccountId { get; set; }
    public decimal OriginalAmount { get; set; }
    public decimal RevaluedAmount { get; set; }
    public decimal GainLoss { get; set; }
    public Guid? JournalEntryId { get; set; }

    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual CurrencyRevaluation Revaluation { get; set; } = null!;
}

public enum ExchangeRateType
{
    Spot = 0,
    Average = 1,
    Historical = 2,
    Closing = 3,
    Budget = 4
}

public enum RevaluationType
{
    PeriodEnd = 0,
    DailyMarkToMarket = 1,
    Manual = 2
}

public enum RevaluationStatus
{
    Draft = 0,
    Simulated = 1,
    Posted = 2
}
