using Anoi.ModuleMessenger.Contracts;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
namespace OberstoneERP.Modules.Inventory.Items.Contracts;
/// <summary>Items-owned publisher acknowledgement of actual PartRevision execution; never mere request receipt.</summary>
[EventName("Erp.Inventory.Items.ChangeImplementationConfirmed.v2")]
public sealed record ItemChangeImplementationConfirmedV2 : ChangeImplementationConfirmedV2;
