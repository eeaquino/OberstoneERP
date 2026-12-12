namespace OberstoneERP.Modules.Inventory.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Records every inventory movement/transaction for audit trail and costing.
/// </summary>
public class InventoryTransaction : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid TransactionTypeId { get; set; }

    /// <summary>Transaction reference number (auto-generated).</summary>
    public string TransactionNumber { get; set; } = string.Empty;

    /// <summary>Date and time of the transaction.</summary>
    public DateTime TransactionDate { get; set; }

    /// <summary>GL posting date (may differ from transaction date).</summary>
    public DateTime? PostingDate { get; set; }

    /// <summary>Source document type (e.g., PurchaseOrder, SalesOrder).</summary>
    public string? SourceDocumentType { get; set; }

    /// <summary>Source document number.</summary>
    public string? SourceDocumentNumber { get; set; }

    /// <summary>Source document line number.</summary>
    public int? SourceDocumentLine { get; set; }

    /// <summary>Reference text or notes.</summary>
    public string? Reference { get; set; }

    /// <summary>Indicates if this transaction has been posted to GL.</summary>
    public bool IsPosted { get; set; }

    /// <summary>GL journal entry ID if posted.</summary>
    public Guid? JournalEntryId { get; set; }

    /// <summary>Total transaction cost value.</summary>
    public decimal TotalCost { get; set; }

    public virtual Company Company { get; set; } = null!;
    public virtual InventoryTransactionType TransactionType { get; set; } = null!;
    public virtual ICollection<InventoryTransactionLine> Lines { get; set; } = [];

    /// <summary>Sequence generator for transaction numbers.</summary>
    public static string GenerateTransactionNumber(string prefix, long sequence, int numberLength = 8)
    {
        return $"{prefix}{sequence.ToString($"D{numberLength}")}";
    }
}
