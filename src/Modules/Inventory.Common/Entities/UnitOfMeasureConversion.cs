namespace OberstoneERP.Modules.Inventory.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines a conversion between two units of measure (e.g., 1 BOX = 12 EA).
/// </summary>
public class UnitOfMeasureConversion : BaseEntity
{
    /// <summary>Guid.Empty for tenant-global conversions; item company for item-specific conversions.</summary>
    public Guid CompanyId { get; set; }
    /// <summary>Non-null uniqueness key: ItemId for item-specific conversions; Guid.Empty for globals.
    /// Legacy rows require backfill when the reviewed migration is generated.</summary>
    public Guid ItemScopeId { get; set; }
    /// <summary>Canonical unordered pair for provider-neutral uniqueness; explicitly stored, not provider-specific computed SQL.</summary>
    public Guid PairUomLowId { get; set; }
    public Guid PairUomHighId { get; set; }
    /// <summary>Base UOM (from).</summary>
    public Guid BaseUomId { get; set; }

    /// <summary>Target UOM (to).</summary>
    public Guid TargetUomId { get; set; }

    /// <summary>Conversion factor: BaseQuantity * Factor = TargetQuantity.</summary>
    public decimal ConversionFactor { get; set; } = 1m;

    /// <summary>Optional: This conversion applies only to a specific item. Null = global.</summary>
    public Guid? ItemId { get; set; }

    /// <summary>Description of the conversion (e.g., "Standard box of 12").</summary>
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public virtual UnitOfMeasure BaseUom { get; set; } = null!;
    public virtual UnitOfMeasure TargetUom { get; set; } = null!;
}
