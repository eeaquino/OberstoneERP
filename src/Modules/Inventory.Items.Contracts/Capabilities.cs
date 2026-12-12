namespace OberstoneERP.Modules.Inventory.Items.Contracts;
/// <summary>Publisher-owned setup capability facts; accounting roles are hints, not authority to select accounts or bypass Finance validation.</summary>
public sealed record PartCapabilitiesV1(bool IsStocked,bool RequiresWarehouse,bool RequiresInventoryCosting,bool RequiresManufacturingMethod,string[] AccountingRoleHints);
