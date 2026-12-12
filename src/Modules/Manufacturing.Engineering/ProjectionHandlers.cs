using Microsoft.Extensions.DependencyInjection;
using OberstoneERP.Setup;
using OberstoneERP.Modules.Inventory.Items.Contracts;
using OberstoneERP.Modules.Inventory.Common.Contracts;
using OberstoneERP.Modules.Finance.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.Common.Contracts;
using OberstoneERP.Modules.Purchasing.Common.Contracts;
using OberstoneERP.Modules.Manufacturing.BillOfMaterials.Contracts;
using OberstoneERP.Modules.Manufacturing.Routing.Contracts;
namespace OberstoneERP.Modules.Manufacturing.Engineering;
internal static class EngineeringProjectionHandlers
{
 internal static IServiceCollection Register(IServiceCollection services)
 {
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(EngineeringPartHandler),typeof(PartChangedV1),"Manufacturing.Engineering",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(EngineeringRevisionHandler),typeof(RevisionReferenceChangedV1),"Manufacturing.Engineering",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(EngineeringBomReleasedHandler),typeof(BomVersionReleasedV1),"Manufacturing.Engineering",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(EngineeringBomChangedHandler),typeof(BomVersionChangedV1),"Manufacturing.Engineering",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(EngineeringRoutingReleasedHandler),typeof(RoutingVersionReleasedV1),"Manufacturing.Engineering",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(EngineeringRoutingChangedHandler),typeof(RoutingVersionChangedV1),"Manufacturing.Engineering",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(EngineeringManufacturingReferenceHandler),typeof(ManufacturingReferenceChangedV1),"Manufacturing.Engineering",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(EngineeringScopeHandler),typeof(ScopeReferenceChangedV1),"Manufacturing.Engineering",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(EngineeringBootstrapReferenceHandler),typeof(BootstrapReferenceChangedV1),"Manufacturing.Engineering",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(EngineeringInventoryReferenceHandler),typeof(InventoryReferenceChangedV1),"Manufacturing.Engineering",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(EngineeringSupplierReferenceHandler),typeof(SupplierReferenceChangedV1),"Manufacturing.Engineering",RebuildHandlerRole.Projection));
  services.AddSingleton(new ProjectionHandlerRegistration(typeof(EngineeringSupplierServiceReferenceHandler),typeof(SupplierServiceReferenceChangedV1),"Manufacturing.Engineering",RebuildHandlerRole.Projection));
  return services;
 }
}
