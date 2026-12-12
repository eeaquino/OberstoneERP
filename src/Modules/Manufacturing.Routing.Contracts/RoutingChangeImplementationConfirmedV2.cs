using Anoi.ModuleMessenger.Contracts;
using OberstoneERP.Modules.Manufacturing.Engineering.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Routing.Contracts;
/// <summary>Routing publisher-owned acknowledgement of actual target execution, not mere request receipt.</summary>
[EventName("Erp.Manufacturing.Routing.ChangeImplementationConfirmed.v2")]
public sealed record RoutingChangeImplementationConfirmedV2 : ChangeImplementationConfirmedV2;
