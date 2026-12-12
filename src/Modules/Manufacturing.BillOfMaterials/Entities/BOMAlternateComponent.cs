namespace OberstoneERP.Modules.Manufacturing.BillOfMaterials.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents a link between a BOM and its alternate/substitute components.
/// Used for "Approved Manufacturer List" (AML) and substitute materials.
/// </summary>
public class BOMAlternateComponent : BaseEntity
{
    public Guid BOMComponentId { get; set; }

    /// <summary>
    /// The alternate item that can replace the original component.
    /// </summary>
    public Guid AlternateItemId { get; set; }

    /// <summary>
    /// Priority of this alternate (lower = more preferred).
    /// </summary>
    public int Priority { get; set; }

    /// <summary>
    /// Conversion factor from original component quantity to alternate quantity.
    /// </summary>
    public decimal ConversionFactor { get; set; } = 1m;

    /// <summary>
    /// The maximum percentage of the original component this alternate can replace.
    /// </summary>
    public decimal MaxSubstitutionPercentage { get; set; } = 1.0m;

    /// <summary>
    /// Whether this alternate can be used automatically without approval.
    /// </summary>
    public bool IsAutoSubstitute { get; set; }

    public DateOnly EffectiveFrom { get; set; }
    public DateOnly? EffectiveTo { get; set; }

    // ── Navigation Properties ──
    public Guid UomId { get; set; }
    public Guid? AlternateRevisionId { get; set; }
    public virtual BOMComponent BOMComponent { get; set; } = null!;
}
