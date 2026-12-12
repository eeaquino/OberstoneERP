namespace OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Payment methods supported by the system.
/// </summary>
public enum PaymentMethod
{
    /// <summary>
    /// Payment by check.
    /// </summary>
    Check = 0,

    /// <summary>
    /// Payment by bank transfer / wire.
    /// </summary>
    WireTransfer = 1,

    /// <summary>
    /// Payment by ACH (Automated Clearing House).
    /// </summary>
    ACH = 2,

    /// <summary>
    /// Payment by credit card.
    /// </summary>
    CreditCard = 3,

    /// <summary>
    /// Payment by cash.
    /// </summary>
    Cash = 4,

    /// <summary>
    /// Payment by direct debit.
    /// </summary>
    DirectDebit = 5,

    /// <summary>
    /// Other payment method.
    /// </summary>
    Other = 99
}