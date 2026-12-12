using Anoi.ModuleMessenger.Contracts;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
namespace OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
/// <summary>BOM-owned executable-action outcome; common payload belongs to Engineering protocol.</summary>
[EventName("Erp.Manufacturing.BillOfMaterials.ChangeImplementationConfirmed.v2")]
public sealed record BomChangeImplementationConfirmedV2 : ChangeImplementationConfirmedV2;
