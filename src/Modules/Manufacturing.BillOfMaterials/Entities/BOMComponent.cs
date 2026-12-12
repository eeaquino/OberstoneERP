namespace OberstoneERP.Modules.Manufacturing.BillOfMaterials.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// A component (material, sub-assembly, or by-product) within a Bill of Material.
/// </summary>
public class BOMComponent : BaseEntity
{
    public Guid BillOfMaterialId { get; set; }

    /// <summary>
    /// The component item (FK to Inventory.Items).
    /// </summary>
    public Guid ComponentItemId { get; set; }

    /// <summary>
    /// Line number for display ordering.
    /// </summary>
    public int LineNumber { get; set; }

    /// <summary>
    /// Quantity of the component needed per base quantity of the parent assembly.
    /// </summary>
    public decimal QuantityPerAssembly { get; set; }

    /// <summary>
    /// Unit of measure for the component quantity.
    /// </summary>
    public string Uom { get; set; } = "EA";

    /// <summary>
    /// Scrap/fall-off percentage applied to this component (0.02 = 2%).
    /// </summary>
    public decimal ScrapPercentage { get; set; }

    /// <summary>
    /// Type: Component, SubAssembly, ByProduct, CoProduct, Option, Reference.
    /// </summary>
    public BOMComponentType ComponentType { get; set; } = BOMComponentType.Component;

    /// <summary>
    /// The operation sequence number where this component is consumed.
    /// </summary>
    public int? OperationSequence { get; set; }

    /// <summary>
    /// Reference designator (e.g., "R1,R2,R3" for PCB assembly).
    /// </summary>
    public string? ReferenceDesignator { get; set; }

    /// <summary>
    /// Optional comment or instruction for this component line.
    /// </summary>
    public string? Comment { get; set; }

    /// <summary>
    /// Whether this component is a backflush item (auto-issued at completion).
    /// </summary>
    public bool IsBackflush { get; set; }

    /// <summary>
    /// Whether quantity can vary when issuing this component.
    /// </summary>
    public bool IsVariableQuantity { get; set; }

    /// <summary>
    /// If this references a sub-assembly BOM, the BOM ID to explode.
    /// </summary>
    public Guid? SubAssemblyBOMId { get; set; }

    /// <summary>
    /// Fixed scrap quantity (in addition to percentage-based scrap).
    /// </summary>
    public decimal FixedScrapQuantity { get; set; }

    // ── Navigation Properties ──
    public Guid UomId { get; set; }
    public Guid? ComponentRevisionId { get; set; }
    public string RevisionPolicy { get; set; } = "None";
    public bool IsFixedQuantity { get; set; }
    public virtual BillOfMaterial BillOfMaterial { get; set; } = null!;
    public virtual BillOfMaterial? SubAssemblyBOM { get; set; }
}

public enum BOMComponentType
{
    Component = 0,
    SubAssembly = 1,
    ByProduct = 2,
    CoProduct = 3,
    Option = 4,
    Reference = 5
}
