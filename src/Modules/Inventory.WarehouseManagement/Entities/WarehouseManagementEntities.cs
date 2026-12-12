namespace OberstoneERP.Modules.Inventory.WarehouseManagement.Entities;
using OberstoneERP.Modules.Finance.Common.Entities;
using OberstoneERP.Modules.Inventory.Common.Entities;

public class Warehouse : BaseEntity
{
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid? SiteId { get; set; }
    public string? Address { get; set; }
    public WarehouseType WarehouseType { get; set; } = WarehouseType.Standard;
    public bool IsReceivingAllowed { get; set; } = true;
    public bool IsShippingAllowed { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual ICollection<BinLocation> BinLocations { get; set; } = [];
    public virtual ICollection<WarehouseZone> Zones { get; set; } = [];
}

public class WarehouseZone : BaseEntity
{
    public Guid WarehouseId { get; set; }
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public ZoneType ZoneType { get; set; } = ZoneType.Storage;
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Warehouse Warehouse { get; set; } = null!;
    public virtual ICollection<BinLocation> BinLocations { get; set; } = [];
}

public class BinLocation : BaseEntity
{
    public Guid WarehouseId { get; set; }
    public Guid? ZoneId { get; set; }
    public Guid CompanyId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string? Aisle { get; set; }
    public string? Rack { get; set; }
    public string? Shelf { get; set; }
    public decimal MaxWeight { get; set; }
    public decimal MaxVolume { get; set; }
    public bool IsPickable { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public virtual Tenant Tenant { get; set; } = null!;
    public virtual Company Company { get; set; } = null!;
    public virtual Warehouse Warehouse { get; set; } = null!;
    public virtual WarehouseZone? Zone { get; set; }
}

public enum WarehouseType { Standard = 0, ColdStorage = 1, Hazardous = 2, Bonded = 3, CrossDock = 4 }
public enum ZoneType { Storage = 0, Receiving = 1, Shipping = 2, Picking = 3, Quality = 4, Return = 5 }
