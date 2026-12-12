namespace OberstoneERP.Modules.Purchasing.PurchaseQuotes.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a line item on an RFQ.
/// </summary>
public class RfqLine : BaseEntity
{
    public Guid RequestForQuoteId { get; set; }
    public Guid CompanyId { get; set; }

    /// <summary>Line number.</summary>
    public int LineNumber { get; set; }

    /// <summary>Item being quoted (optional).</summary>
    public Guid? ItemId { get; set; }

    /// <summary>Item code.</summary>
    public string? ItemCode { get; set; }

    /// <summary>Description of the item/service.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Quantity requested.</summary>
    public decimal Quantity { get; set; }

    /// <summary>Unit of measure.</summary>
    public string? UnitOfMeasure { get; set; }

    /// <summary>Estimated budget price (for internal comparison).</summary>
    public decimal? EstimatedUnitPrice { get; set; }

    /// <summary>Required delivery date.</summary>
    public DateTime? RequiredDeliveryDate { get; set; }

    /// <summary>Specification or drawing reference.</summary>
    public string? SpecificationReference { get; set; }

    /// <summary>Notes for this line.</summary>
    public string? Notes { get; set; }

    // Navigation
    public virtual RequestForQuote RequestForQuote { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
}
