namespace OberstoneERP.Modules.Inventory.LotSerial.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Closure table for lot traceability — pre-computes ALL ancestor/descendant
/// relationships between lots, enabling any-depth forward and backward tracing
/// with a single indexed query (no recursive CTEs).
///
/// <para>
/// <b>How it works:</b> When a <see cref="LotTransaction"/> is recorded (e.g.,
/// Lot A → Lot B), the closure table is updated:
/// </para>
///
/// <list type="number">
///   <item>Insert the direct link: (Ancestor=A, Descendant=B, Depth=1)</item>
///   <item>For every existing ancestor of A (say X→A), insert (X→B, Depth=X.Depth+1)</item>
///   <item>For every existing descendant of B (say B→C), insert (A→C, Depth=B.Depth+1)</item>
///   <item>For cross-products: (X→C, Depth=X.Depth+B.Depth+1)</item>
/// </list>
///
/// <para>
/// <b>Query examples (all O(1) with indexes):</b>
/// </para>
/// <list type="bullet">
///   <item>All lots that went INTO Lot F (full backward trace):<br/>
///       <c>WHERE DescendantLotId = @lotFId ORDER BY Depth</c></item>
///   <item>All lots that came FROM Lot A (full forward trace):<br/>
///       <c>WHERE AncestorLotId = @lotAId ORDER BY Depth</c></item>
///   <item>Direct children of Lot A only:<br/>
///       <c>WHERE AncestorLotId = @lotAId AND Depth = 1</c></item>
///   <item>Complete path from A to F:<br/>
///       <c>WHERE AncestorLotId = @lotAId AND DescendantLotId = @lotFId</c></item>
/// </list>
/// </summary>
public class LotTrace : BaseEntity
{
    public Guid CompanyId { get; set; }

    /// <summary>The source lot at any level of the chain.</summary>
    public Guid AncestorLotId { get; set; }

    /// <summary>The destination lot at any level of the chain.</summary>
    public Guid DescendantLotId { get; set; }

    /// <summary>
    /// Number of hops from ancestor to descendant.
    /// 1 = direct relationship (recorded in LotTransaction).
    /// 2+ = indirect (transitive).
    /// </summary>
    public int Depth { get; set; }

    /// <summary>
    /// Total quantity of the ancestor lot consumed across this trace path.
    /// For depth=1, this equals the LotTransaction.SourceQuantity.
    /// For depth>1, this is the cumulative quantity.
    /// </summary>
    public decimal AncestorQuantity { get; set; }

    /// <summary>
    /// Total quantity of the descendant lot produced across this trace path.
    /// For depth=1, this equals the LotTransaction.DestinationQuantity.
    /// </summary>
    public decimal DescendantQuantity { get; set; }

    /// <summary>
    /// Materialized path for debugging and display.
    /// Example: "LOT-RAW001 > LOT-SUB-A > LOT-FG-001"
    /// </summary>
    public string? TracePath { get; set; }

    /// <summary>
    /// The direct LotTransaction that created the first hop in this chain.
    /// Null for the self-referencing row (depth=0, not stored; depth starts at 1).
    /// </summary>
    public Guid? FirstTransactionId { get; set; }

    /// <summary>
    /// The direct LotTransaction that created the last hop in this chain.
    /// </summary>
    public Guid? LastTransactionId { get; set; }

    /// <summary>Indicates if this is a direct (depth=1) relationship.</summary>
    public bool IsDirect { get; set; }

    // Navigation
    public virtual Company Company { get; set; } = null!;
    public virtual LotNumber AncestorLot { get; set; } = null!;
    public virtual LotNumber DescendantLot { get; set; } = null!;
}
