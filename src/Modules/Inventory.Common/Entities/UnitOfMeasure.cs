namespace OberstoneERP.Modules.Inventory.Common.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Defines a unit of measure for inventory items.
/// </summary>
public class UnitOfMeasure : BaseEntity
{
    /// <summary>Unique UOM code (e.g., "EA", "KG", "L", "BOX").</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>Display name (e.g., "Each", "Kilogram", "Liter").</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Base unit symbol (e.g., "ea", "kg", "L").</summary>
    public string? Symbol { get; set; }

    /// <summary>UOM class (e.g., Quantity, Weight, Volume, Length).</summary>
    public UomClass UomClass { get; set; } = UomClass.Quantity;

    /// <summary>Decimal places for display/rounding.</summary>
    public int DecimalPlaces { get; set; } = 2;

    /// <summary>Indicates if this is the system default UOM for its class.</summary>
    public bool IsSystemDefault { get; set; }

    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }

    public virtual ICollection<UnitOfMeasureConversion> BaseConversions { get; set; } = [];
    public virtual ICollection<UnitOfMeasureConversion> TargetConversions { get; set; } = [];
}

public enum UomClass
{
    Quantity = 0,
    Weight = 1,
    Volume = 2,
    Length = 3,
    Area = 4,
    Time = 5,
    Packing = 6
}
