namespace OberstoneERP.Modules.Inventory.Items;
public sealed class TreeRequest { public Guid? ParentId { get; set; } public int Page { get; set; } = 1; public int PageSize { get; set; } = 25; public bool IncludeInactive { get; set; } }
