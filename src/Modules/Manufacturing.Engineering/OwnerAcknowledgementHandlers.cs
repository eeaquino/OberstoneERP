using Anoi.ModuleMessenger.Contracts;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Manufacturing.Routing.Contracts;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
using OberstoneERP.Modules.Inventory.Items.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Engineering;
public sealed class EngineeringItemChangeConfirmationHandler(IModuleStore<EngineeringModule> store):IIntegrationEventHandler<ItemChangeImplementationConfirmedV2>
{
 public Task HandleAsync(ItemChangeImplementationConfirmedV2 m,CancellationToken ct=default)=>EngineeringChangeCoordinator.Apply(store,m,"Inventory.Items",ct);
}
public sealed class EngineeringBomChangeConfirmationHandler(IModuleStore<EngineeringModule> store):IIntegrationEventHandler<BomChangeImplementationConfirmedV2>
{
 public Task HandleAsync(BomChangeImplementationConfirmedV2 m,CancellationToken ct=default)=>EngineeringChangeCoordinator.Apply(store,m,"Manufacturing.BillOfMaterials",ct);
}
public sealed class EngineeringRoutingChangeConfirmationHandler(IModuleStore<EngineeringModule> store):IIntegrationEventHandler<RoutingChangeImplementationConfirmedV2>
{
 public Task HandleAsync(RoutingChangeImplementationConfirmedV2 m,CancellationToken ct=default)=>EngineeringChangeCoordinator.Apply(store,m,"Manufacturing.Routing",ct);
}
