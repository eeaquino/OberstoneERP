namespace OberstoneERP.Modules.Inventory.Items.Entities;

using OberstoneERP.Modules.Finance.Common.Entities;

/// <summary>
/// Represents an item group / category for organizing and classifying inventory items.
/// Supports hierarchical grouping.
/// </summary>
public class ItemGroup : BaseEntity
{
    /// <summary>Parent group for hierarchical structure.</summary>
    public Guid? ParentItemGroupId { get; set; }

    /// <summary>Company this group belongs to.</summary>
    public Guid CompanyId { get; set; }

    /// <summary>Unique group code within the company.</summary>
    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>Hierarchy level (0 = root).</summary>
    public int Level { get; set; }

    /// <summary>Materialized path for hierarchy traversal.</summary>
    public string? HierarchyPath { get; set; }

    /// <summary>Default GL inventory account for items in this group.</summary>
    public Guid? DefaultInventoryAccountId { get; set; }

    /// <summary>Default GL COGS account for items in this group.</summary>
    public Guid? DefaultCogsAccountId { get; set; }

    /// <summary>Default GL purchase accrual account.</summary>
    public Guid? DefaultPurchaseAccrualAccountId { get; set; }

    /// <summary>Default GL sales revenue account.</summary>
    public Guid? DefaultSalesRevenueAccountId { get; set; }

    /// <summary>Default costing method for items in this group.</summary>
    public CostingMethod? DefaultCostingMethod { get; set; }

    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }

    // Navigation
    public virtual ItemGroup? ParentItemGroup { get; set; }
    public virtual ICollection<ItemGroup> ChildItemGroups { get; set; } = [];
    public virtual ICollection<Item> Items { get; set; } = [];
}
