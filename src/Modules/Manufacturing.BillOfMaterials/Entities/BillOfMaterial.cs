namespace OberstoneERP.Modules.Manufacturing.BillOfMaterials.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Bill of Material header — defines the assembly/finished good and its version.
/// A BOM can be Manufacturing, Engineering, Planning, or Service type.
/// </summary>
public class BillOfMaterial : BaseEntity
{
    public Guid CompanyId { get; set; }
    public Guid? SiteId { get; set; }

    /// <summary>
    /// The assembled/finished item (FK to Inventory.Items).
    /// </summary>
    public Guid AssemblyItemId { get; set; }

    /// <summary>
    /// Unique BOM code within the company.
    /// </summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// Display name or revision label (e.g., "Widget A - Rev 3").
    /// </summary>
    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    /// <summary>
    /// BOM type: Manufacturing, Engineering, Planning, Service, Phantom.
    /// </summary>
    public BOMType BOMType { get; set; } = BOMType.Manufacturing;

    /// <summary>
    /// Revision/version number for this BOM.
    /// </summary>
    public string VersionLabel { get; set; } = "1.0";
    public Guid BomFamilyId { get; set; }
    public Guid? PartRevisionId { get; set; }
    public Guid BaseUomId { get; set; }
    public Guid? ClonedFromVersionId { get; set; }
    public string? ReleasedSnapshotJson { get; set; }
    public string? ReleasedSourceVersionsJson { get; set; }
    // Canonical release history; never inferred from the later mutable eligibility Version.
    public long? ReleasedSourceVersion { get; set; }
    public string? ReleasedEventJson { get; set; }
    public DateTimeOffset? ReleasedAt { get; set; }

    /// <summary>
    /// Who approved this BOM version.
    /// </summary>
    public Guid? ApprovedBy { get; set; }

    /// <summary>
    /// When this BOM version was approved.
    /// </summary>
    public DateTime? ApprovedAt { get; set; }

    /// <summary>
    /// Date from which this BOM version is effective.
    /// </summary>
    public DateOnly EffectiveFrom { get; set; }

    /// <summary>
    /// Date after which this BOM version expires.
    /// </summary>
    public DateOnly? EffectiveTo { get; set; }

    /// <summary>
    /// Base quantity this BOM produces (e.g., 1 EA, 100 KG).
    /// </summary>
    public decimal BaseQuantity { get; set; } = 1m;

    /// <summary>
    /// Unit of measure for the base quantity.
    /// </summary>
    public string BaseUom { get; set; } = "EA";

    /// <summary>
    /// Status: Draft, Active, Inactive, Archived.
    /// </summary>
    public BOMStatus Status { get; set; } = BOMStatus.Draft;

    /// <summary>
    /// Whether this is the primary/current BOM for the assembly item.
    /// </summary>
    public bool IsPrimary { get; set; }

    /// <summary>
    /// Yield percentage (1.0 = 100% yield).
    /// </summary>
    public decimal YieldPercentage { get; set; } = 1.0m;

    public bool IsActive { get; set; } = true;

    // ── Navigation Properties ──
    public virtual ICollection<BOMComponent> Components { get; set; } = [];
}

public enum BOMType
{
    Manufacturing = 0,
    Engineering = 1,
    Planning = 2,
    Service = 3,
    Phantom = 4,
    Refurbish = 5
}

public enum BOMStatus
{
    Draft = 0,
    Active = 1,
    Inactive = 2,
    Archived = 3
}
