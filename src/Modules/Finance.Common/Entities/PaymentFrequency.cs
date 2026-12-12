namespace OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Frequency of recurring payments or installments.
/// </summary>
public enum PaymentFrequency
{
    Weekly = 0,
    BiWeekly = 1,
    Monthly = 2,
    Quarterly = 3,
    SemiAnnually = 4,
    Annually = 5,
    BulletAtMaturity = 6
}